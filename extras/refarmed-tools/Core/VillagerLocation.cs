using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Classificação do acesso do jogador, independente da presença ou do vínculo do morador com o
/// edifício.</summary>
public enum VillagerAccess { Public, Restricted, Closed, Unreachable, Unknown }

/// <summary>Nome do destino acompanhado da condição de acesso e da justificativa para o cartão.</summary>
public sealed record VillagerLocation(string Place, VillagerAccess Access, string Detail)
{
    public string AccessLabel => Access switch
    {
        VillagerAccess.Public => "Acesso livre",
        VillagerAccess.Restricted => "Acesso restrito",
        VillagerAccess.Closed => "Fora do horário",
        VillagerAccess.Unreachable => "Inacessível",
        _ => "Acesso incerto"
    };
}

/// <summary>Traduz a cena e os horários da partida em indicações de acesso. Uma área atribuída pode ser um
/// cômodo privado.</summary>
public static class VillagerLocations
{
    // FarmVillager.place is a pair of 16-bit values (map, area), not a host pointer.
    // Area IDs were correlated with the game's daily schedule and verified on eddc19d6.
    /// <summary>Confere a identidade do ator e a combinação de mapa e área antes de interpretar o local
    /// atribuído.</summary>
    public static VillagerLocation? Assigned(ReadOnlySpan<byte> actor, short id, int weekday, int minute, int season)
    {
        if (actor.Length != VillagerOverlay.ActorSize || BinaryPrimitives.ReadInt16LittleEndian(actor) != id)
            return null;
        uint place = BinaryPrimitives.ReadUInt32LittleEndian(actor[44..]);
        int area = (int)(place >> 16);
        int map = (int)(place & 0xffff);
        bool valid = area switch
        {
            >= 1 and <= 6 => map == 0,
            >= 8 and <= 10 => map == 7,
            >= 12 and <= 15 => map == 11,
            >= 20 and <= 42 => map == 19,
            >= 44 and <= 46 => map == 43,
            >= 48 and <= 50 => map == 47,
            >= 52 and <= 53 => map == 51,
            54 => map == 54,
            _ => false
        };
        if (!valid)
            return null;
        return Describe(area, id, weekday, minute, season);
    }

    /// <summary>Busca a próxima etapa pública ainda prevista no itinerário do ator e interrompe a leitura se
    /// o horário deixar de ser coerente.</summary>
    public static string? NextPublic(ReadOnlySpan<byte> actor, short id, int weekday, int minute, int season)
    {
        if (Assigned(actor, id, weekday, minute, season) is null || minute < 360)
            return null;
        int step = BinaryPrimitives.ReadUInt16LittleEndian(actor[34..]);
        int delay = BinaryPrimitives.ReadInt16LittleEndian(actor[10..]);
        if (step >= 30 || delay is < -1440 or > 1440)
            return null;
        // 30 steps of 8 bytes, each holding the starting minute and the map/area pair.
        // Stop at midnight or at an irregular schedule (events can replace this array).
        int previous = minute;
        for (int i = step + 1; i < 30; i++)
        {
            var entry = actor.Slice(228 + i * 8, 8);
            int start = BinaryPrimitives.ReadInt16LittleEndian(entry) + delay;
            int area = BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]);
            if (start < previous || start >= 1440 || area == 0)
                break;
            previous = start;
            var next = Describe(area, id, weekday, start, season);
            if (start > minute && next?.Access == VillagerAccess.Public)
                return $"Próximo local público previsto: {start / 60:00}:{start % 60:00} · {next.Place}.";
        }
        return null;
    }

    /// <summary>Resolve as diferenças entre fachada, balcão, residência e outros espaços do mesmo
    /// edifício.</summary>
    public static VillagerLocation? Describe(int area, short id, int weekday, int minute, int season) => area switch
    {
        1 => Open("Fazenda"), 2 => Private("Casa da fazenda"), 4 => Open("Galinheiro"),
        5 => Open("Celeiro"), 6 => Open("Estufa"),
        8 => Open("Fora do rancho Yodel"),
        9 => Business("Rancho Yodel · loja", weekday, minute, 9, 15, 1),
        10 => Private("Rancho Yodel · residência"),
        12 => Open("Fontes termais"),
        13 => Open("Montanha · trilha"), 14 => Open("Lago da montanha"), 15 => Open("Pico da montanha"),
        20 => Open(id == 34 ? "Rua da casa de Ellen" : "Rua da biblioteca"),
        21 => Business("Biblioteca", weekday, minute, 10, 16, 1),
        22 => Residence("Casa de Basil · térreo", minute),
        23 => Private("Casa de Basil · andar superior"),
        24 => Residence("Casa do prefeito", minute), 25 => Residence("Casa de Ellen", minute),
        26 => Open("Fora da hospedaria"),
        27 when id == 35 && (minute < 780 || minute >= 960) => Restricted("Hospedaria · Won", "Normalmente só está disponível ao público das 13h às 16h. Fora desse período, pode estar em um cômodo privado ou não estar visível."),
        27 when id is 5 or 11 && (minute < 540 || minute >= 1020) => Restricted("Hospedaria · alojamento", "Pode estar em seu quarto, cujo acesso depende de amizade. O cômodo exato dentro desta área não foi confirmado."),
        27 => Business("Hospedaria", weekday, minute, 8, 21, -1),
        28 => Private("Hospedaria · aposentos"),
        29 => Open("Fora do supermercado"),
        30 => Business("Supermercado · loja", weekday, minute, 8, 18, 0, 2),
        31 => Private("Supermercado · residência"),
        32 => Business("Clínica · atendimento", weekday, minute, 9, 18, 3),
        33 => Private("Clínica · aposentos"),
        34 => Open("Rua da ferraria e vinícola"),
        35 => Business("Ferraria", weekday, minute, 9, 16, 4),
        36 => Business("Vinícola", weekday, minute, 9, 12, 6),
        37 => Private("Vinícola · residência"),
        38 => Restricted("Vinícola · armazém", "Área de trabalho; o acesso pode depender do emprego, da amizade ou de um evento."),
        39 => Open("Fora da igreja"), 40 => Business("Casa dos duendes", weekday, minute, 10, 17, -1),
        41 when id == 10 && minute >= 780 && minute < 960 => Restricted("Igreja · Carter", "Pode estar atendendo no confessionário; a disponibilidade depende dos eventos da partida."),
        41 => Business("Igreja", weekday, minute, 10, 17, -1),
        42 => Open("Praça"),
        44 => Open(id == 32 ? "Praia · píer" : "Praia"),
        45 => Unreachable("Casa de Zack", "Esta casa não tem entrada disponível normalmente no BTN. Aguarde o personagem sair."),
        46 => Uncertain("Quiosque da praia", "O acesso ao interior não foi confirmado. Procure Kai quando estiver do lado de fora."),
        48 => Open("Fora da granja"),
        49 => Business("Granja · loja", weekday, minute, 11, 16, 0),
        50 => Private("Granja · residência"),
        52 => Open("Bosque do lenhador"),
        53 => Business("Casa de Gotz", weekday, minute, 11, 17, 0, 6),
        54 when id == 25 && season != 1 => Unreachable("Fora da vila", "Kai normalmente visita a vila somente no verão."),
        54 => Unreachable("Fora das áreas visitáveis", "O jogo atribuiu uma posição de evento ou ausência, sem destino visitável confirmado."),
        _ => null
    };

    /// <summary>Classifica o acesso a uma localização estimada quando a sessão não confirma a presença do
    /// morador.</summary>
    public static VillagerLocation Predicted(string? place, short id, int weekday, int minute, int season)
    {
        if (place is null)
            return id == 25 && season != 1 ? Unreachable("Fora da vila", "Kai normalmente só visita no verão.") :
                Uncertain("Local desconhecido", "A rotina não indica um local neste horário. Aguarde uma nova leitura.");
        return place switch
        {
            "Supermercado · residência" => Private(place),
            "Supermercado · loja" or "Supermercado" => Business(place, weekday, minute, 8, 18, 0, 2),
            "Casa de Zack" => Describe(45, id, weekday, minute, season)!,
            "Casa de Basil" or "Casa de Anna" or "Casa de Ellen" or "Casa do prefeito" => Residence(place, minute),
            "Hospedaria · aposentos" => Private(place),
            "Hospedaria" or "Hospedaria · andar de cima" or "Hospedaria · térreo" => Business(place, weekday, minute, 8, 21, -1),
            "Ferraria" => Describe(35, id, weekday, minute, season)!,
            "Clínica" => Describe(32, id, weekday, minute, season)!,
            "Biblioteca" => Describe(21, id, weekday, minute, season)!,
            "Rancho Yodel" => Describe(9, id, weekday, minute, season)!,
            "Granja" => Describe(49, id, weekday, minute, season)!,
            "Vinícola" => Describe(36, id, weekday, minute, season)!,
            "Armazém da vinícola" => Describe(38, id, weekday, minute, season)!,
            "Casa de Gotz" => Describe(53, id, weekday, minute, season)!,
            "Igreja" => Describe(41, id, weekday, minute, season)!,
            "Loja da praia" => Describe(46, id, weekday, minute, season)!,
            _ => Open(place)
        };
    }

    private static VillagerLocation Open(string place) => new(place, VillagerAccess.Public, "Área normalmente acessível.");
    private static VillagerLocation Private(string place) => Restricted(place, "Área privada; a entrada pode ficar trancada e depender da amizade ou de eventos. Procure em área pública se a porta estiver fechada.");
    private static VillagerLocation Restricted(string place, string detail) => new(place, VillagerAccess.Restricted, detail);
    private static VillagerLocation Unreachable(string place, string detail) => new(place, VillagerAccess.Unreachable, detail);
    private static VillagerLocation Uncertain(string place, string detail) => new(place, VillagerAccess.Unknown, detail);
    private static VillagerLocation Residence(string place, int minute) => minute >= 600 && minute < 1020
        ? new(place, VillagerAccess.Public, "Período usual de visitas. A porta pode estar fechada se os moradores estiverem fora ou durante eventos.") :
        new(place, VillagerAccess.Closed, "Fora do período usual de visitas. A entrada pode depender da amizade.");

    private static VillagerLocation Business(string place, int weekday, int minute, int start, int end, int dayOff, int secondDayOff = -1)
    {
        if (weekday == dayOff || weekday == secondDayOff || minute < start * 60 || minute >= end * 60)
            return new(place, VillagerAccess.Closed, "Fora do horário comercial usual; a entrada pode variar com amizade e eventos.");
        return new(place, VillagerAccess.Public, "Horário público usual. Eventos e a amizade podem afetar o acesso.");
    }
}
