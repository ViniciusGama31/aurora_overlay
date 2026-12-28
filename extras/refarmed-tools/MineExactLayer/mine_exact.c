#include <windows.h>
#include <bcrypt.h>
#include <limits.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

// Esta camada compartilha com o Aurora os estados da visita e os resultados dos comandos ao vivo.
enum { WIDTH = 10, CELLS = WIDTH * WIDTH, SLOT_COUNT = 8, RAM_SIZE = 0x200000 };
// EMPTY representa uma escavação válida sem prêmio. UNCHANGED indica uma célula excluída
// do sorteio. O editor da grade e o minimapa precisam preservar essa distinção.
enum { EMPTY = 0, WINTER_BERRY = 6, WINTER_SPECIAL = 7, WATERFALL_BERRY = 7, STAIRS = 254, UNCHANGED = 255 };
enum { WINTER = 0x37, WATERFALL = 0x43 };
enum { NORMAL = 1, EXACT, STOPPING, UNAVAILABLE, READY };
enum { APPLY = 1, STOP };
enum { NONE, INCOMPATIBLE, TRANSITION, DIRTY, STALE, INVALID_GRID, NOT_SOLO, ARM_FAILED };

// Cada binário revisado tem uma disposição própria. A identificação usa o conteúdo do arquivo,
// pois duas compilações podem exibir a mesma versão ao jogador.
typedef struct {
    uint8_t digest[32];
    uint32_t cpu, ram, scratch, input_script, machine, role, player_two, status, serial;
    uint32_t frame, ladder, loot, reward;
} GameLayout;

static const GameLayout layouts[] = {
    { // eddc19d6
        { 0x09, 0x4b, 0x25, 0x58, 0x79, 0xb7, 0x71, 0xb8,
          0xb7, 0x33, 0xa3, 0x1d, 0xa0, 0x41, 0x9d, 0xe4,
          0xde, 0x6c, 0x2b, 0xf2, 0x17, 0x57, 0xea, 0xac,
          0xbd, 0x18, 0x2b, 0x57, 0x87, 0x7f, 0xee, 0x1f },
        0xA88CD8, 0x1A80A00, 0x1C80A00, 0x1A6F008 + 3344, 0x1A2B560,
        0x1CC3D64, 0x1CC9858, 0x1EFD7B0, 0x1EFD7B4,
        0x1C6C80, 0x5339E4, 0x534744, 0x533C14
    },
    { // 546c8427
        { 0xad, 0x4a, 0x85, 0x45, 0x5b, 0xfe, 0x1c, 0x4d,
          0xed, 0xa7, 0x0f, 0xe9, 0xb2, 0x52, 0xf8, 0x9f,
          0x1d, 0x8d, 0xcf, 0x63, 0x94, 0x06, 0x23, 0x3c,
          0xdd, 0x89, 0x28, 0xaf, 0xc3, 0xc8, 0x76, 0xa2 },
        0xAAED18, 0x1C11470, 0x1E11470, 0x1BFD878 + 3352, 0x1BB9D90,
        0x1E547D4, 0x1E5A2C8, 0x20962B0, 0x20962B4,
        0x1E7B40, 0x555214, 0x555F74, 0x555444
    },
    { // ac93bee1, ReFarmed 1.22 PT-BR
        { 0x4f, 0x8b, 0xa9, 0xe0, 0x8c, 0x39, 0x61, 0xa3,
          0x2c, 0x15, 0xed, 0xca, 0xa5, 0xb0, 0xa0, 0x4f,
          0xab, 0x29, 0x05, 0x29, 0x3f, 0x9f, 0xa6, 0xac,
          0x5b, 0x89, 0x27, 0xb4, 0xe3, 0x4e, 0x36, 0xdc },
        0xAAED18, 0x1C16200, 0x1E16200, 0x1C02608 + 3352, 0x1BBEB20,
        0x1E59564, 0x1E5F058, 0x209B040, 0x209B044,
        0x1E8020, 0x555724, 0x556484, 0x555954
    }
};
static const GameLayout *layout;

// Os endereços de cena abaixo pertencem à RAM do jogo. O perfil da build descreve os dados específicos do
// port.
enum {
    GUEST_OVERLAY = 0xB7E20,
    GUEST_AREA = 0xA0464,
    GUEST_SECONDARY_AREA = 0xA0466,
    GUEST_FLAG = 0x6C844,
    GUEST_PENDING_FLAG = 0x6C87C,
    GUEST_FLOOR = 0x12D110,
    GUEST_PREVIOUS_COL = 0x12D114,
    GUEST_PREVIOUS_ROW = 0x12D116,
    GUEST_GRID = 0x12D126,
    GUEST_MINE_FLAGS = 0x12D510,
    GUEST_QUADS = 0x9E5F8,
    GUEST_LOOT_WEIGHTS = 0x127FE8,
    GUEST_LOOT_IDS = 0x128128,
    GUEST_WINTER_WEIGHTS = 0x128088,
    GUEST_WINTER_IDS = 0x128138,
    GAME_STATE_LOADED = 3
};

// Contrato binário com MineExactConnection. A proposta do painel e a resposta do jogo têm revisões
// independentes.
// O painel publica command_revision e a proposta. O jogo devolve status_revision, o estado
// e a grade confirmada. O campo area, embora anterior a status_revision, pertence à resposta.
typedef struct {
    uint32_t magic;
    uint32_t version;
    volatile LONG command_revision;
    uint32_t command;
    uint32_t command_stage;
    uint8_t command_cells[CELLS];
    uint32_t area;
    uint8_t reserved[4];
    volatile LONG status_revision;
    uint32_t state;
    uint32_t stage;
    int32_t floor;
    uint32_t processed;
    uint32_t reason;
    uint8_t cells[CELLS];
    uint32_t visit;
} MineMapping;

// O canal de edição aceita um lote por vez. Todas as comparações são verificadas antes da
// primeira substituição no limite do quadro.
// O canal de comandos é separado da grade. Os dois lados precisam concordar quanto ao cabeçalho e à
// capacidade.
enum { LIVE_CAPACITY = 65536, LIVE_HEADER = 48 };
typedef struct {
    volatile LONG revision;
    volatile LONG acknowledged;
    uint32_t result, serial, area, overlay, size, count;
    // enabled vem do painel. reserved[0] é a confirmação de prontidão da camada (LiveOffset + 36).
    uint32_t enabled, reserved[3];
    uint8_t data[LIVE_CAPACITY];
} LiveMapping;
// Os tamanhos e deslocamentos são parte do contrato com o código gerenciado e devem ser conferidos a cada
// mudança.
_Static_assert(offsetof(LiveMapping, data) == LIVE_HEADER, "Live command header");

_Static_assert(sizeof(MineMapping) == 256, "Mine exact mapping size");
_Static_assert(offsetof(MineMapping, command_cells) == 20, "Command cell offset");
_Static_assert(offsetof(MineMapping, status_revision) == 128, "Status revision offset");
_Static_assert(offsetof(MineMapping, cells) == 152, "Status cell offset");
_Static_assert(offsetof(MineMapping, visit) == 252, "Visit offset");


// Os índices da tabela de prêmios não têm o mesmo significado nas duas minas.
static const uint16_t loot_ids[SLOT_COUNT] = { 0, 102, 312, 124, 123, 122, 96, 103 };
static const uint16_t winter_ids[SLOT_COUNT] = { 0, 312, 102, 96, 97, 98, 103, 99 };
static const DWORD arm_exception = 0xE0420115;
static const uint32_t enabled_slots = 0x55;
static const uint32_t frame_slot = 0x01;

static MineMapping *mapping;
static LiveMapping *live;
static const uint8_t *image, *ram;
static volatile uint32_t *guest_registers;
static uintptr_t frame_site, ladder_site, loot_site, reward_site;
static DWORD game_thread;
static HANDLE trace_file;
// Somente a grade aceita pelo jogo pode orientar a visualização de achados no minimapa.
static uint8_t committed[CELLS];
static uint32_t stage, visit, processed, serial, command_error;
static int previous_floor = -1;
static unsigned previous_area;
static BOOL exact, stopping;
static volatile LONG armed;

// Diagnóstico opcional em stderr. A ausência de uma saída válida não altera a partida.
static void trace(const char *event, unsigned first, unsigned second, unsigned third, unsigned fourth)
{
    if (!trace_file || trace_file == INVALID_HANDLE_VALUE)
        return;
    char line[128];
    int length = snprintf(line, sizeof(line), "mine-exact %s %u %u %u %u\n", event, first, second, third, fourth);
    DWORD written;
    if (length > 0 && length < (int)sizeof(line))
        WriteFile(trace_file, line, (DWORD)length, &written, NULL);
}

// Use memcpy para ler escalares sem exigir alinhamento natural dos campos no bloco recebido.
// O formato little-endian do jogo coincide com o da plataforma Windows x64.
static uint16_t load16(const uint8_t *address)
{
    uint16_t value;
    memcpy(&value, address, sizeof(value));
    return value;
}

static uint32_t load32(const uint8_t *address)
{
    uint32_t value;
    memcpy(&value, address, sizeof(value));
    return value;
}

// Identifica a mina pelo contexto da cena para distinguir uma visita válida de uma transição.
static unsigned mine_area(void)
{
    unsigned area = load16(ram + GUEST_AREA);
    return load32(ram + GUEST_OVERLAY) == 6 && (area == WATERFALL || area == WINTER) ? area : 0;
}

// As operações do complemento dependem de uma partida solo compatível.
static BOOL solo(void)
{
    return load32(image + layout->role) == 0 && load32(image + layout->player_two) == 0 &&
        load32(image + layout->machine) == 0 && image[layout->input_script] == 0 &&
        (load32(ram + GUEST_FLAG) & ((1u << 15) | (1u << 16))) == 0;
}

// Limita as mudanças ao conjunto de campos suportados. Uma área válida da memória pode conter dados alheios
// ao catálogo.
static BOOL allowed_write(uint32_t address, uint32_t length)
{
    uint32_t end = address + length;
    if (length == 0 || address >= RAM_SIZE || length > RAM_SIZE - address)
        return FALSE;
    if (address == 0x6C874 && length == 4)
        return TRUE;
    if (address == 0x12D110 || address == 0x128088)
        return address == 0x128088 && length == 160;
    if ((address == 0xBFE64 || address == 0xBF52A) && length == 2)
        return TRUE;
    return (address >= 0x70CF0 && end <= 0x71DFC) ||
        (address >= 0x71DFC && end <= 0x74124 && length == 2 &&
            ((address - 0x71DFC) % 8) == 2) ||
        (address >= 0x742EC && end <= 0x7AD04 && length <= 4);
}

// Processa um lote por revisão. Toda comparação precisa ser válida antes de qualquer alteração na partida.
static void consume_live(void)
{
    if (!live || !live->enabled)
        return;
    uint32_t revision = (uint32_t)live->revision;
    if (revision == 0 || (revision & 1) || revision == (uint32_t)live->acknowledged)
        return;
    uint32_t count = live->count, size = live->size;
    uint32_t result = 2; /* stale or malformed */
    if (!solo() || live->serial != load32(image + layout->serial) ||
        live->overlay != load32(ram + GUEST_OVERLAY) ||
        live->area != load32(ram + GUEST_AREA) || count == 0 || count > 3000 || size > LIVE_CAPACITY)
        goto acknowledge;

    // LiveBatch.Encode mantém a ordem endereço, tamanho, indicador, valor anterior e, se
    // houver escrita, valor novo. A revisão só é liberada ao final das duas passagens.
    uint32_t pos = 0;
    for (uint32_t i = 0; i < count; ++i) {
        if (pos > size || size - pos < 12)
            goto acknowledge;
        uint32_t address = load32(live->data + pos);
        uint32_t length = load32(live->data + pos + 4);
        uint32_t write = load32(live->data + pos + 8);
        pos += 12;
        if (!length || address >= RAM_SIZE || length > RAM_SIZE - address ||
            write > 1 || length > (size - pos) / (write + 1) ||
            (write && !allowed_write(address, length)) ||
            memcmp(ram + address, live->data + pos, length) != 0)
            goto acknowledge;
        pos += length * (write + 1);
    }
    // A área, a revisão e a disponibilidade do canal podem mudar entre a prévia do painel e o momento de
    // aplicação.
    if (pos != size || revision != (uint32_t)live->revision || !live->enabled)
        goto acknowledge;
    // Agora todas as condições foram comparadas com o mesmo estado inicial. Uma entrada apenas
    // de consulta ocupa espaço no lote, mas deve ser ignorada na fase de aplicação.
    pos = 0;
    for (uint32_t i = 0; i < count; ++i) {
        uint32_t address = load32(live->data + pos);
        uint32_t length = load32(live->data + pos + 4);
        uint32_t write = load32(live->data + pos + 8);
        pos += 12;
        if (write)
            memcpy((void *)(ram + address), live->data + pos + length, length);
        pos += length * (write + 1);
    }
    result = 1;
// O resultado deve estar disponível antes de sinalizar ao painel que pode reutilizar o espaço do lote.
acknowledge:
    live->result = result;
    InterlockedExchange(&live->acknowledged, (LONG)revision);
}

// Um achado único já coletado ou pendente de entrega não pode reaparecer na mesma visita.
static BOOL item_available(unsigned mask)
{
    return ((load32(ram + GUEST_FLAG) | load32(ram + GUEST_PENDING_FLAG)) & mask) == 0;
}

// O índice interno do andar começa em zero. A interface apresenta a primeira linha como andar 1.
static const uint8_t *weight_row(unsigned area, int floor)
{
    return ram + (area == WINTER ? GUEST_WINTER_WEIGHTS : GUEST_LOOT_WEIGHTS) + floor * SLOT_COUNT * sizeof(uint16_t);
}

// A tabela do jogo agrupa por coluna. A grade compartilhada agrupa por linha. Manter a
// conversão aqui evita espelhar a escada e os achados na diagonal do minimapa.
static uint8_t recorded_tile(int floor, unsigned col, unsigned row)
{
    return ram[GUEST_GRID + floor * CELLS + col * WIDTH + row];
}

// Verifica se o andar ainda está intacto e reúne as posições que podem participar do sorteio.
static BOOL ready_grid(int floor, BOOL eligible[CELLS], uint16_t weights[SLOT_COUNT])
{
    if (floor < 0 || floor >= WIDTH)
        return FALSE;
    BOOL winter = previous_area == WINTER;
    const uint8_t *row = weight_row(previous_area, floor);
    const uint8_t *ids = ram + (winter ? GUEST_WINTER_IDS : GUEST_LOOT_IDS);
    const uint16_t *expected = winter ? winter_ids : loot_ids;
    unsigned sum = 0;
    for (unsigned slot = 0; slot < SLOT_COUNT; ++slot) {
        weights[slot] = load16(row + slot * sizeof(uint16_t));
        if (weights[slot] > 100 || load16(ids + slot * sizeof(uint16_t)) != expected[slot])
            return FALSE;
        sum += weights[slot];
    }
    if (sum < 100 || (!winter && sum != 100))
        return FALSE;

    // Em andares posteriores, confira a descida registrada no andar anterior antes de excluir
    // a vizinhança da entrada. Uma referência inconsistente invalida a proposta inteira.
    int upstairs_col = -1, upstairs_row = -1;
    if (floor > 0) {
        upstairs_col = load16(ram + GUEST_PREVIOUS_COL);
        upstairs_row = load16(ram + GUEST_PREVIOUS_ROW);
        if (upstairs_col <= 0 || upstairs_col >= WIDTH - 1 || upstairs_row <= 0 || upstairs_row >= WIDTH - 1 ||
            recorded_tile(floor - 1, (unsigned)upstairs_col, (unsigned)upstairs_row) != 2)
            return FALSE;
    }

    unsigned count = 0;
    for (int row = 0; row < WIDTH; ++row) {
        for (int col = 0; col < WIDTH; ++col) {
            unsigned cell = (unsigned)(row * WIDTH + col);
            if (recorded_tile(floor, (unsigned)col, (unsigned)row) != 0)
                return FALSE;
            BOOL excluded = row == 0 || row == WIDTH - 1 || col == 0 || col == WIDTH - 1 ||
                (floor > 0 && col >= upstairs_col - 2 && col <= upstairs_col + 2 &&
                    row >= upstairs_row - 2 && row <= upstairs_row + 2);
            eligible[cell] = FALSE;
            if (excluded)
                continue;
            uint32_t quad = load32(ram + GUEST_QUADS + (row * 45 + col) * sizeof(uint32_t));
            if ((quad & 3) != 0 || quad < 0x80000000U || quad > 0x80000000U + RAM_SIZE - sizeof(uint32_t))
                return FALSE;
            eligible[cell] = (ram[quad - 0x80000000U] & 8) != 0;
            count += eligible[cell] != FALSE;
        }
    }
    return count != 0;
}

// Valida a proposta recebida contra o estado da mina, os prêmios possíveis e os limites de itens únicos.
static BOOL valid_layout(const uint8_t cells[CELLS], const BOOL eligible[CELLS],
    const uint16_t weights[SLOT_COUNT], int floor)
{
    BOOL winter = previous_area == WINTER;
    unsigned ladders = 0, berries = 0, specials = 0, sum = 0;
    // O início da faixa precisa caber no sorteio de 0 a 99. No inverno uma entrada com peso
    // positivo pode já estar fora desse intervalo devido à soma dos pesos anteriores.
    unsigned first_roll[SLOT_COUNT];
    for (unsigned slot = 0; slot < SLOT_COUNT; ++slot) {
        first_roll[slot] = sum;
        sum += weights[slot];
    }
    for (unsigned cell = 0; cell < CELLS; ++cell) {
        uint8_t outcome = cells[cell];
        if (!eligible[cell]) {
            if (outcome != UNCHANGED)
                return FALSE;
        } else if (outcome == STAIRS) {
            ++ladders;
        } else if (outcome != EMPTY) {
            if (outcome >= SLOT_COUNT || weights[outcome] == 0 || first_roll[outcome] >= 100)
                return FALSE;
            if (outcome == (winter ? WINTER_BERRY : WATERFALL_BERRY))
                ++berries;
            if (winter && outcome == WINTER_SPECIAL)
                ++specials;
        }
    }
    // O último andar não tem descida. Os limites de itens únicos dependem tanto dos achados
    // já recolhidos quanto dos que aguardam entrega.
    return ladders == (floor < WIDTH - 1 ? 1u : 0u) &&
        berries <= (item_available(winter ? 4 : 2) ? 1u : 0u) && specials <= (item_available(1) ? 1u : 0u);
}

// Publica uma visão coerente do estado, da visita, do andar e da grade confirmada para a interface.
static void publish(uint32_t state, int floor, uint32_t reason)
{
    if (mapping->status_revision != 0 && mapping->state == state && mapping->floor == floor &&
        mapping->reason == reason && mapping->stage == stage && mapping->visit == visit &&
        mapping->processed == processed)
        return;
    LONG next = mapping->status_revision == (LONG)0xFFFFFFFEu ? 2 : (LONG)((uint32_t)mapping->status_revision + 2u);
    InterlockedExchange(&mapping->status_revision, (LONG)((uint32_t)next - 1u));
    mapping->area = previous_area;
    mapping->state = state;
    mapping->floor = floor;
    mapping->reason = reason;
    mapping->stage = stage;
    mapping->visit = visit;
    mapping->processed = processed;
    if (state == EXACT || state == STOPPING)
        memcpy(mapping->cells, committed, CELLS);
    InterlockedExchange(&mapping->status_revision, next);
    if (state == NORMAL || state == READY)
        trace("normal", (unsigned)floor, stage, visit, reason);
}

// Só consome uma proposta completa e dirigida ao andar atual. Um pedido antigo nunca deve valer para o andar
// seguinte.
static void pull_command(BOOL stable, BOOL ready, int floor, const BOOL eligible[CELLS],
    const uint16_t weights[SLOT_COUNT])
{
    uint32_t before = (uint32_t)mapping->command_revision;
    if (!before || (before & 1) != 0 || before == processed)
        return;
    MemoryBarrier();
    uint32_t action = mapping->command, requested_stage = mapping->command_stage;
    uint8_t cells[CELLS];
    memcpy(cells, mapping->command_cells, CELLS);
    MemoryBarrier();
    if (before != (uint32_t)mapping->command_revision)
        return;
    processed = before;
    command_error = NONE;
    if (requested_stage != stage) {
        command_error = STALE;
    // Ao desligar, preserve os achados já anunciados enquanto o jogador permanecer neste andar.
    } else if (action == STOP && exact) {
        stopping = TRUE;
        trace("stop", (unsigned)(floor + 1), stage, visit, 0);
    } else if (action == APPLY) {
        if (!ready || exact) {
            command_error = stable ? DIRTY : TRANSITION;
        } else if (!valid_layout(cells, eligible, weights, floor)) {
            command_error = INVALID_GRID;
        } else {
            memcpy(committed, cells, CELLS);
            exact = TRUE;
            trace("accepted", (unsigned)(floor + 1), stage, visit, processed);
        }
    }
}

// O valor zero identifica uma visita ou um estágio ainda não inicializado.
static uint32_t increment(uint32_t value)
{
    return value == UINT32_MAX ? 1 : value + 1;
}

// Mantém o contexto da visita e invalida a opção exata ao trocar de andar ou carregar um estado salvo.
static void observe_frame(CONTEXT *thread)
{
    // Os comandos gerais também precisam funcionar fora das minas. Consuma-os antes de
    // classificar a área para a máquina de estados da mineração.
    consume_live();
    uint32_t current_serial = load32(image + layout->serial);
    BOOL loaded = current_serial != serial && load32(image + layout->status) == GAME_STATE_LOADED;
    serial = current_serial;
    unsigned area = solo() ? mine_area() : 0;
    BOOL inside = area != 0;
    int floor = inside ? load16(ram + GUEST_FLOOR) : -1;
    BOOL changed_mine = area != previous_area;
    // Uma visita pode incluir vários andares. A identidade do andar muda com mais frequência que a da visita.
    if (changed_mine || loaded) {
        previous_area = area;
        visit = increment(visit);
    }
    if (floor != previous_floor || changed_mine || loaded) {
        exact = FALSE;
        stopping = FALSE;
        command_error = NONE;
        stage = increment(stage);
        previous_floor = floor;
    }
    BOOL stable = inside && floor >= 0 && floor < WIDTH &&
        load16(ram + GUEST_SECONDARY_AREA) != 0x42 && (load32(ram + GUEST_MINE_FLAGS) & 0xE000) == 0;
    BOOL eligible[CELLS];
    uint16_t weights[SLOT_COUNT];
    BOOL ready = stable && !exact && ready_grid(floor, eligible, weights);
    pull_command(stable, ready, floor, eligible, weights);
    uint32_t reason = command_error;
    uint32_t state = NORMAL;
    if (!solo()) {
        reason = NOT_SOLO;
    } else if (exact) {
        state = stopping ? STOPPING : EXACT;
    } else if (ready) {
        state = READY;
    } else if (reason == NONE && inside) {
        reason = stable ? DIRTY : TRANSITION;
    }
    publish(state, stable ? floor + 1 : 0, reason);
    // Fora do modo exato basta acompanhar os quadros. O diagnóstico também observa os sorteios originais.
    BOOL watch_digs = exact || (trace_file && trace_file != INVALID_HANDLE_VALUE);
    if (watch_digs) {
        thread->Dr1 = ladder_site;
        thread->Dr2 = loot_site;
        thread->Dr3 = reward_site;
    }
    thread->Dr7 = (thread->Dr7 & ~(DWORD64)enabled_slots) | (watch_digs ? enabled_slots : frame_slot);
}

// Só associe uma escavação à grade quando o par de coordenadas couber no terreno.
// Na dúvida, preserve o comportamento original com UNCHANGED.
static unsigned read_dig_cell(unsigned caller_stack)
{
    const uint32_t sp = guest_registers[29] + caller_stack;
    const uint8_t *position;
    if ((sp & 0x7FFFFC00U) == 0x1F800000U && (sp & 0x3FFU) <= 0x3DCU)
        position = image + layout->scratch + (sp & 0x3FFU) + 32;
    else if ((sp & 0x1F800000U) == 0 && (sp & 0x1FFFFFU) <= 0x1FFFDCU)
        position = ram + (sp & 0x1FFFFFU) + 32;
    else
        return UNCHANGED;
    unsigned col = load16(position), row = load16(position + 2);
    return col < WIDTH && row < WIDTH ? row * WIDTH + col : UNCHANGED;
}

// Converta a categoria aprovada na grade no primeiro valor da faixa de sorteio correspondente.
static unsigned loot_roll(unsigned area, int floor, unsigned outcome)
{
    unsigned sum = 0;
    const uint8_t *row = weight_row(area, floor);
    // A partir da soma total, o seletor do jogo devolve o item zero sem efeitos de coleta.
    unsigned end = outcome == EMPTY ? SLOT_COUNT : outcome;
    for (unsigned slot = 0; slot < end; ++slot)
        sum += load16(row + slot * sizeof(uint16_t));
    return sum;
}

// Mantém a correspondência entre a célula escavada e a grade aceita durante o modo exato.
static void observe_dig(CONTEXT *thread, uintptr_t instruction)
{
    unsigned area = mine_area();
    if ((uintptr_t)thread->Rsi != (uintptr_t)guest_registers || !area || !solo())
        return;
    int floor = load16(ram + GUEST_FLOOR);
    if (floor < 0 || floor >= WIDTH)
        return;
    BOOL winter = area == WINTER;
    BOOL apply = exact && area == previous_area && floor == previous_floor && serial == load32(image + layout->serial);
    // O seletor de prêmios reserva 40 bytes na pilha do jogo. As coordenadas ficam no chamador.
    unsigned dig_cell = read_dig_cell(instruction == loot_site ? 40 : 0);
    uint32_t original = guest_registers[2];
    if (instruction == ladder_site) {
        if (apply && dig_cell < CELLS && committed[dig_cell] != UNCHANGED)
            guest_registers[2] = committed[dig_cell] == STAIRS ? 0 : INT_MAX;
        trace("ladder", (unsigned)(floor + 1), dig_cell, original, guest_registers[2]);
    } else if (instruction == loot_site) {
        if (apply && dig_cell < CELLS && committed[dig_cell] < SLOT_COUNT) {
            unsigned outcome = committed[dig_cell];
            if ((outcome == (winter ? WINTER_BERRY : WATERFALL_BERRY) && !item_available(winter ? 4 : 2)) ||
                (winter && outcome == WINTER_SPECIAL && !item_available(1)))
                outcome = EMPTY;
            guest_registers[2] = loot_roll(area, floor, outcome);
        }
        trace("loot", (unsigned)(floor + 1), dig_cell, original, guest_registers[2]);
    } else {
        unsigned expected = UNCHANGED;
        if (apply && dig_cell < CELLS && committed[dig_cell] < SLOT_COUNT)
            expected = (winter ? winter_ids : loot_ids)[committed[dig_cell]];
        trace("result", (unsigned)(floor + 1), dig_cell, expected, original);
    }
}

// Os eventos alheios à sessão devem prosseguir sem intervenção do complemento.
static LONG CALLBACK observe(EXCEPTION_POINTERS *exception)
{
    CONTEXT *thread = exception->ContextRecord;
    DWORD code = exception->ExceptionRecord->ExceptionCode;
    uintptr_t instruction = (uintptr_t)exception->ExceptionRecord->ExceptionAddress;
    if ((code != arm_exception && code != EXCEPTION_SINGLE_STEP) || GetCurrentThreadId() != game_thread)
        return EXCEPTION_CONTINUE_SEARCH;

    if (code == arm_exception) {
        trace("arming", (unsigned)thread->Dr7, thread->ContextFlags, game_thread, 0);
        if ((thread->Dr7 & 0xFFU) != 0)
            return EXCEPTION_CONTINUE_EXECUTION;
        thread->ContextFlags |= CONTEXT_DEBUG_REGISTERS;
        thread->Dr0 = frame_site;
        thread->Dr1 = ladder_site;
        thread->Dr2 = loot_site;
        thread->Dr3 = reward_site;
        thread->Dr7 = (thread->Dr7 & ~0xFFFF00FFULL) | frame_slot;
        InterlockedExchange(&armed, TRUE);
        return EXCEPTION_CONTINUE_EXECUTION;
    }

    if (!armed)
        return EXCEPTION_CONTINUE_SEARCH;
    if (instruction == frame_site)
        observe_frame(thread);
    else if (instruction == ladder_site || instruction == loot_site || instruction == reward_site)
        observe_dig(thread, instruction);
    else
        return EXCEPTION_CONTINUE_SEARCH;

    thread->ContextFlags |= CONTEXT_DEBUG_REGISTERS;
    thread->Dr6 = 0;
    thread->EFlags |= 1 << 16;
    return EXCEPTION_CONTINUE_EXECUTION;
}

// Confere se o executável em uso pertence a uma das builds para as quais há dados validados.
static BOOL verified_executable(void)
{
    static const uint8_t frame_code[] = { 0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54 };
    static const uint8_t ladder_code[] = { 0x8B, 0x46, 0x40, 0x8B, 0x56, 0x08, 0x8B, 0x4E };
    static const uint8_t loot_code[] = { 0x8B, 0x46, 0x08, 0x89, 0x46, 0x18, 0x48, 0xB8 };
    static const uint8_t reward_code[] = { 0x8B, 0x56, 0x08, 0x8B, 0x4E, 0x74, 0x83, 0xC1 };
    wchar_t path[32768];
    DWORD length = GetModuleFileNameW(NULL, path, ARRAYSIZE(path));
    if (length == 0 || length == ARRAYSIZE(path))
        return FALSE;
    HANDLE file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_DELETE, NULL, OPEN_EXISTING,
        FILE_FLAG_SEQUENTIAL_SCAN, NULL);
    if (file == INVALID_HANDLE_VALUE)
        return FALSE;

    HMODULE bcrypt = LoadLibraryExW(L"bcrypt.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!bcrypt) {
        CloseHandle(file);
        return FALSE;
    }
    __typeof__(&BCryptOpenAlgorithmProvider) open_algorithm =
        (__typeof__(&BCryptOpenAlgorithmProvider))GetProcAddress(bcrypt, "BCryptOpenAlgorithmProvider");
    __typeof__(&BCryptCreateHash) create_hash =
        (__typeof__(&BCryptCreateHash))GetProcAddress(bcrypt, "BCryptCreateHash");
    __typeof__(&BCryptHashData) update_hash =
        (__typeof__(&BCryptHashData))GetProcAddress(bcrypt, "BCryptHashData");
    __typeof__(&BCryptFinishHash) finish_hash =
        (__typeof__(&BCryptFinishHash))GetProcAddress(bcrypt, "BCryptFinishHash");
    __typeof__(&BCryptDestroyHash) destroy_hash =
        (__typeof__(&BCryptDestroyHash))GetProcAddress(bcrypt, "BCryptDestroyHash");
    __typeof__(&BCryptCloseAlgorithmProvider) close_algorithm =
        (__typeof__(&BCryptCloseAlgorithmProvider))GetProcAddress(bcrypt, "BCryptCloseAlgorithmProvider");
    BCRYPT_ALG_HANDLE algorithm = NULL;
    BCRYPT_HASH_HANDLE hash = NULL;
    uint8_t digest[32], bytes[16384];
    BOOL valid = FALSE;
    if (!open_algorithm || !create_hash || !update_hash || !finish_hash || !destroy_hash || !close_algorithm ||
        open_algorithm(&algorithm, BCRYPT_SHA256_ALGORITHM, NULL, 0) < 0 ||
        create_hash(algorithm, &hash, NULL, 0, NULL, 0, 0) < 0)
        goto cleanup;

    for (;;) {
        DWORD count;
        if (!ReadFile(file, bytes, sizeof(bytes), &count, NULL))
            goto cleanup;
        if (count == 0)
            break;
        if (update_hash(hash, bytes, count, 0) < 0)
            goto cleanup;
    }
    if (finish_hash(hash, digest, sizeof(digest), 0) < 0)
        goto cleanup;
    layout = NULL;
    for (size_t i = 0; i < ARRAYSIZE(layouts); i++) {
        if (memcmp(digest, layouts[i].digest, sizeof(digest)) == 0) {
            layout = &layouts[i];
            break;
        }
    }
    valid = layout != NULL &&
        memcmp(image + layout->frame, frame_code, sizeof(frame_code)) == 0 &&
        memcmp(image + layout->ladder, ladder_code, sizeof(ladder_code)) == 0 &&
        memcmp(image + layout->loot, loot_code, sizeof(loot_code)) == 0 &&
        memcmp(image + layout->reward, reward_code, sizeof(reward_code)) == 0;

cleanup:
    if (hash)
        destroy_hash(hash);
    if (algorithm)
        close_algorithm(algorithm, 0);
    FreeLibrary(bcrypt);
    CloseHandle(file);
    return valid;
}

// Inicializa a sessão solicitada pelo Aurora. Ausência dos requisitos mantém as funções dependentes
// indisponíveis.
void mine_exact_connect(void)
{
    static LONG started;
    if (InterlockedCompareExchange(&started, 1, 0) != 0)
        return;
    wchar_t name[96];
    DWORD length = GetEnvironmentVariableW(L"REFARMED_MINE_MAPPING", name, ARRAYSIZE(name));
    const wchar_t prefix[] = L"Local\\Refarmed.MineExact.";
    if (length == 0 || length >= ARRAYSIZE(name) || wcsncmp(name, prefix, ARRAYSIZE(prefix) - 1) != 0)
        return;
    HANDLE connection = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name);
    if (!connection)
        return;
    mapping = MapViewOfFile(connection, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(*mapping));
    if (mapping && mapping->magic == 0x454E494D && mapping->version == 3) {
        // A versão 2 contém apenas a grade. A versão 3 pode mapear também o canal de edição.
        // Mantenha a visualização original caso a extensão não esteja disponível.
        uint8_t *whole = MapViewOfFile(connection, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0,
            sizeof(*mapping) + sizeof(*live));
        if (whole) {
            UnmapViewOfFile(mapping);
            mapping = (MineMapping *)whole;
            live = (LiveMapping *)(whole + sizeof(*mapping));
        }
    }
    CloseHandle(connection);
    if (!mapping)
        return;
    if (mapping->magic != 0x454E494D || (mapping->version != 2 && mapping->version != 3)) {
        UnmapViewOfFile(mapping);
        mapping = NULL;
        return;
    }

    image = (const uint8_t *)GetModuleHandleW(NULL);
    if (!verified_executable()) {
        publish(UNAVAILABLE, 0, INCOMPATIBLE);
        return;
    }
    wchar_t trace_flag[2];
    if (GetEnvironmentVariableW(L"REFARMED_MINE_TRACE", trace_flag, ARRAYSIZE(trace_flag)) == 1 && trace_flag[0] == L'1')
        trace_file = GetStdHandle(STD_ERROR_HANDLE);
    if (IsDebuggerPresent()) {
        trace("debugger-present", 0, 0, 0, 0);
        publish(UNAVAILABLE, 0, ARM_FAILED);
        return;
    }

    ram = image + layout->ram;
    guest_registers = (volatile uint32_t *)(image + layout->cpu);
    frame_site = (uintptr_t)image + layout->frame;
    ladder_site = (uintptr_t)image + layout->ladder;
    loot_site = (uintptr_t)image + layout->loot;
    reward_site = (uintptr_t)image + layout->reward;
    game_thread = GetCurrentThreadId();
    serial = load32(image + layout->serial);
    HMODULE owner;
    // A sessão do jogo pode sobreviver ao fechamento do launcher. O módulo que atende aos
    // eventos precisa permanecer válido durante toda a vida do processo.
    if (!GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
        (const char *)(uintptr_t)observe, &owner)) {
        trace("pin-failed", GetLastError(), 0, 0, 0);
        publish(UNAVAILABLE, 0, ARM_FAILED);
        return;
    }
    if (!AddVectoredExceptionHandler(1, observe)) {
        trace("register-failed", GetLastError(), 0, 0, 0);
        publish(UNAVAILABLE, 0, ARM_FAILED);
        return;
    }
    trace("registered", game_thread, 0, 0, 0);
    RaiseException(arm_exception, 0, 0, NULL);
    BOOL ready = InterlockedCompareExchange(&armed, 0, 0) != 0;
    if (live)
        live->reserved[0] = ready ? 1 : 0;
    trace("armed", ready != FALSE, 0, 0, 0);
    publish(ready ? NORMAL : UNAVAILABLE, 0, ready ? NONE : ARM_FAILED);
}
