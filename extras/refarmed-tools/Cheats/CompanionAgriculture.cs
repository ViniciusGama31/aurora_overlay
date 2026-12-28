using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Refarmed.Tools.AgriculturePlanner;

namespace Refarmed.Tools.Cheats;

// Planejamento agrícola da janela principal. O desenho é local e apenas as previsões seguem para a Jornada.
internal sealed partial class Companion
{
    // O rascunho fica separado do plano enviado. Mudanças de dia, perfil ou fazenda
    // exigem uma nova leitura antes de publicar tarefas.
    private AgricultureInput? plantingInput;
    private AgricultureEditor? plantingEditor;
    private AgriculturePlanner.Saved? plantingSaved;
    private int plantingCell, plantingSeed, plantingMask;
    private bool plantingCompare, plantingZoom;
    private AgricultureBed? plantingMove;
    private string plantingMessage = "";

    // A posição de cada descrição acompanha AgricultureStrategy e o vetor Names usado na comparação.
    private static readonly string[] PlantingNotes =
    [
        "Maior lucro entre os espaços encontrados, para uma semeadura por lote e o saldo livre.",
        "Um canteiro com pouca rega e colheita. As áreas protegidas permanecem.",
        "Prioriza cultivos citados no roteiro desta estação e reserva duas unidades por lote.",
        "Prioriza variedade e as 100 vendas de cada cultura básica para abrir sementes especiais.",
        "Prioriza os gostos do guia e reserva até três unidades por lote para presentes.",
        "Equilibra rendimento, tempo até a colheita e variedade. Reserva uma unidade por lote."
    ];

    /// <summary>
    /// Combina terreno e orçamento referentes à mesma data e minuto. Uma restauração invalida a amostra.
    /// </summary>
    private AgricultureInput? ReadAgricultureInput()
    {
        var session = IntegratedGameSession();
        if (session == null || !session.SupportsFarmOverlay) return null;
        // O tempo da partida continua correndo durante as duas leituras. Uma nova tentativa cobre
        // o caso em que a virada de minuto ocorre entre o levantamento e o orçamento.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (session.SaveStateSerial is not uint serial) return null;
            var survey = session.ReadSurvey();
            if (survey is not { InField: true, Field: { } field }) continue;
            var sample = session.ReadJourney();
            if (sample == null || !sample.Options.PriceKnown) continue;
            int date = JourneyHistory.DayIndex(sample.Year, sample.Season, sample.Day);
            if (survey.Date != date || survey.Minute != sample.Minute) continue;
            // As remessas são os 15 primeiros contadores da fazenda, na ordem do catálogo.
            var sales = Crops.ToDictionary(c => c.Seed, c => (int)session.Read(0x711C4 + 2 * (c.Seed - 0x22), 2));
            if (session.SaveStateSerial != serial || !OutdoorWatering.InOutdoorFarm(session.Read)) continue;
            var seeds = Crops.ToDictionary(c => c.Seed, c => sample.Values.GetValueOrDefault($"tool-id:{c.Seed}"));
            var available = field.Tiles.Select(tile => tile.Cover == GroundCover.Free).ToArray();
            // Sem vínculo para esta fazenda e data, o plano continua simulável, mas não gera tarefas.
            var linked = journal?.FarmToken == sample.FarmToken && journal.Date == date ? journal : null;
            return new(linked?.Id ?? "", sample.FarmToken, date, sample.Money, sample.Options.HardMode,
                sample.Options.CropWalk, sample.Values.GetValueOrDefault("tool:watering-can"), available,
                seeds, sales.Values.All(n => n <= 999) ? sales : null, linked?.Route ?? "Normal", PlantingGifts(sample));
        }
        return null;
    }

    /// <summary>
    /// Traduz as preferências dos moradores em prioridades por semente para a estratégia de relacionamentos.
    /// </summary>
    private static Dictionary<int, int> PlantingGifts(JourneySnapshot sample)
    {
        var people = JourneyBook.People.Where(p => sample.Affection.GetValueOrDefault(p.Name) <
            (JourneyHistory.Candidates.Contains(p.Name) ? 65535 : 255)).ToArray();
        if (people.Length == 0) people = JourneyBook.People.ToArray();
        // Pondere as duas melhores reações por 2 e 1. O resultado orienta a escolha da cultura,
        // sem tentar calcular quantos pontos de afeto o presente concederá.
        var gifts = people.SelectMany(p => JourneyBook.Gifts(p.Name)).Where(g => g.Reaction <= 1)
            .GroupBy(g => g.Id).ToDictionary(g => g.Key, g => g.Sum(x => x.Reaction == 0 ? 2 : 1));
        return Crops.ToDictionary(c => c.Seed, c => gifts.GetValueOrDefault(c.Produce));
    }

    /// <summary>Formata a quantidade de canteiros nas comparações de estratégias, com concordância no singular.</summary>
    private static string BedCount(int count) => count == 1 ? "1 canteiro" : $"{count} canteiros";

    /// <summary>
    /// Abre a simulação e recupera o rascunho correspondente à fazenda, estação e Jornada ativas.
    /// </summary>
    private void ShowAgriculture(StackPanel body)
    {
        dashboardManualSearch = true;
        body.Children.Clear();
        Link(body, "← Fazenda", () => OpenIntegratedTab("Fazenda"));
        try
        {
            var input = ReadAgricultureInput();
            if (input is not { Valid: true })
            {
                Note(body, "Visite o campo externo em uma partida solo com leitura da Jornada disponível. Confira também as opções de preço no launcher.");
                Link(body, "Atualizar terreno", () => ShowAgriculture(body));
                return;
            }
            // Trocar de estação ou partida inicia outro histórico de edição. Dentro da mesma
            // estação, uma mudança de recursos apenas invalida a operação de mover em andamento.
            if (!SameSeason(plantingInput, input) || plantingEditor == null)
            {
                plantingSaved = input.Linked ? AgriculturePlanner.Load(input) : null;
                plantingEditor = new(plantingSaved?.Draft ?? Calculate(input, StartingLayout(input), AgricultureStrategy.Balanced));
                plantingCell = plantingEditor.Layout.Beds.FirstOrDefault()?.Origin ?? 0;
                plantingSeed = 0x22 + Math.Min(input.Season, 2) * 5;
                plantingMask = input.CropWalk ? AgricultureBed.Full : AgricultureBed.Open;
                plantingMove = null;
                plantingCompare = plantingSaved?.Draft == null;
                plantingMessage = "";
            }
            else if (!StillCurrent(plantingInput!, input))
            {
                plantingMove = null;
                plantingMessage = "Terreno ou recursos atualizados. Edições preservadas. Recalcule os espaços livres.";
            }
            else plantingMessage = "Terreno atualizado.";
            plantingInput = input;
            DrawAgriculture(body);
        }
        catch (Exception error) when (PlantingError(error))
        {
            Note(body, $"Não foi possível abrir o planejamento. {error.Message}");
            Link(body, "Tentar de novo", () => ShowAgriculture(body));
        }
    }

    /// <summary>Classifica as falhas esperadas de validação, leitura da partida e armazenamento do rascunho.</summary>
    private static bool PlantingError(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or
            ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception;

    /// <summary>Executa uma edição local e mantém a mensagem de erro na página de planejamento.</summary>
    private void PlantingAction(StackPanel body, Action action)
    {
        plantingMessage = "";
        try { action(); }
        catch (Exception error) when (PlantingError(error)) { plantingMessage = error.Message; }
        DrawAgriculture(body);
    }

    /// <summary>
    /// Confere a partida novamente antes de salvar, publicar ou retirar as previsões da agenda.
    /// </summary>
    private void PublishPlanting(bool apply, bool withdraw)
    {
        var input = plantingInput!;
        var latest = ReadAgricultureInput();
        if (latest == null || !StillCurrent(input, latest))
            throw new InvalidOperationException("A partida mudou. Atualize o terreno antes de continuar.");
        plantingSaved = AgriculturePlanner.Save(latest, plantingEditor!.Layout, apply, withdraw);
        // A Jornada só precisa recalcular as tarefas quando as previsões são publicadas ou retiradas.
        if (apply || withdraw) Replan();
        plantingMessage = apply ? "Tarefas previstas incluídas na Jornada. A lavoura do jogo não foi alterada." :
            withdraw ? "Previsões retiradas da Jornada. O rascunho continua salvo." : "Rascunho salvo para esta estação.";
    }

    /// <summary>
    /// Monta comparação, edição e resumo a partir do mesmo rascunho para preservar as áreas protegidas no
    /// recálculo.
    /// </summary>
    private void DrawAgriculture(StackPanel body)
    {
        var input = plantingInput!;
        var editor = plantingEditor!;
        var layout = editor.Layout;
        body.Children.Clear();
        void Act(Action action) => PlantingAction(body, action);
        var navigation = Row(body, 2);
        Link(navigation, "← Fazenda", () => OpenIntegratedTab("Fazenda"));
        Link(navigation, "Atualizar terreno", () => ShowAgriculture(body));
        Note(body, $"Simulação · {DateLabel(input.Date)}", 18);
        Note(body, $"{input.Available.Count(free => free)} espaços livres · {input.Money:N0} G" +
            (input.HardMode ? " · Modo difícil" : "") + (input.CropWalk ? " · Passagem livre" : " · Com corredores"));
        if (plantingMessage.Length > 0) Note(body, plantingMessage, 15);
        if (!input.Linked)
        {
            Note(body, "Prévia local. Vincule uma Jornada para salvar e agendar.");
            Link(body, "Selecionar Jornada", () => OpenIntegratedTab("Jornada"));
        }
        if (input.Season == 3)
        {
            Note(body, "Inverno · a lavoura externa não produz nesta estação. A estufa tem regras próprias.");
            return;
        }
        void Change(AgricultureLayout updated) => Act(() => { plantingMove = null; editor.Replace(updated); });
        if (plantingCompare)
        {
            Link(body, "Voltar ao rascunho sem escolher", () => Act(() => plantingCompare = false));
            Note(body, "Comparar • estimativas até o dia 30", 17);
            Note(body, $"Até {BedCount(layout.MaxBeds)} · {layout.CashReserve:N0} G protegidos. Escolher só muda o rascunho.");
            // Avalie as alternativas sobre o mesmo plano de origem. Somente o clique em uma delas
            // registra uma substituição no histórico de desfazer.
            foreach (AgricultureStrategy strategy in Enum.GetValues<AgricultureStrategy>())
            {
                var option = Calculate(input, layout, strategy);
                var result = Evaluate(input, option);
                Link(body, $"{Names[(int)strategy]} · {BedCount(option.Beds.Length)}", () => Act(() =>
                {
                    editor.Replace(option);
                    plantingCompare = false;
                    plantingMove = null;
                }), strategy == layout.Strategy);
                Note(body, PlantingNotes[(int)strategy]);
                PlantingSummary(body, result);
                if (strategy == AgricultureStrategy.Journey) Note(body, CompareRoute(input, option));
            }
            return;
        }
        Note(body, Names[(int)layout.Strategy] + " · " + BedCount(layout.Beds.Length), 17);
        var tools = Row(body, 2);
        Link(tools, "Comparar 6 planos", () => Act(() => plantingCompare = true));
        Link(tools, "Recalcular livres", () => Change(Calculate(input, layout, layout.Strategy)));
        var resultNow = Evaluate(input, layout);
        PlantingSummary(body, resultNow);
        if (layout.Strategy == AgricultureStrategy.Journey) Note(body, CompareRoute(input, layout));
        void History(Action step) => Act(() => { plantingMove = null; step(); });
        var history = Row(body, 3);
        Link(history, "Desfazer", () => History(editor.Undo)).IsEnabled = editor.CanUndo;
        Link(history, "Refazer", () => History(editor.Redo)).IsEnabled = editor.CanRedo;
        Link(history, plantingZoom ? "Mapa inteiro" : "Ampliar", () => Act(() => plantingZoom = !plantingZoom));
        var selectedBed = editor.At(plantingCell);
        var map = new PlanningMap(input, layout, plantingZoom, plantingCell, cell => Act(() => plantingCell = cell));
        body.Children.Add(map);
        string kind = selectedBed is not null ? Crop(selectedBed.Seed).Name + (selectedBed.Locked ? " · protegido" : "") :
            layout.Corridors.Contains(plantingCell) ? "Passagem protegida" :
            input.Available[plantingCell] ? "Livre" : "Ocupado no jogo";
        Note(body, Position(plantingCell) + " · " + kind, 16);
        Note(body, "Marrom livre · cinza ocupado · azul passagem · contorno claro protegido.");
        var arrows = Row(body, 4);
        void MoveCursor(int offset) => Act(() => plantingCell += offset);
        Link(arrows, "←", () => MoveCursor(-1)).IsEnabled = plantingCell % FarmOverlay.Columns > 0;
        Link(arrows, "↑", () => MoveCursor(-FarmOverlay.Columns)).IsEnabled = plantingCell >= FarmOverlay.Columns;
        Link(arrows, "↓", () => MoveCursor(FarmOverlay.Columns)).IsEnabled = plantingCell < AgriculturePlanner.Size - FarmOverlay.Columns;
        Link(arrows, "→", () => MoveCursor(1)).IsEnabled = plantingCell % FarmOverlay.Columns < FarmOverlay.Columns - 1;
        // O primeiro clique guarda a origem. Adie a alteração até validar o canto escolhido no destino.
        if (plantingMove is { } moving)
        {
            Note(body, "Selecione o novo canto superior esquerdo.");
            var move = Row(body, 2);
            Link(move, "Mover para cá", () => Act(() =>
            {
                editor.Put(plantingCell, moving.Seed, moving.Mask, moving);
                plantingMove = null;
            }));
            Link(move, "Cancelar mudança", () => Act(() => plantingMove = null));
            return;
        }
        var edit = Row(body, 2);
        Link(edit, "Abrir passagem", () => Act(() => editor.Erase(plantingCell, false)));
        Link(edit, "Apagar canteiro", () => Act(() => editor.Erase(plantingCell, true))).IsEnabled = selectedBed != null;
        Link(edit, "Mover canteiro", () => Act(() => plantingMove = selectedBed)).IsEnabled = selectedBed != null;
        Link(edit, "Desproteger", () => Act(() => editor.Unlock(plantingCell))).IsEnabled =
            selectedBed?.Locked == true || layout.Corridors.Contains(plantingCell);
        Note(body, "Clique no mapa e escolha um cultivo. O canto superior esquerdo inicia um lote de até 3 × 3. Cada alteração fica protegida no recálculo.");
        var crops = Row(body, 2);
        foreach (var c in Crops.Where(c => c.Season == input.Season))
            Link(crops, c.Name, () => Act(() => plantingSeed = c.Seed), c.Seed == plantingSeed);
        var seed = Crop(plantingSeed);
        var prices = new PortOptions { HardMode = input.HardMode };
        Note(body, $"{seed.Name} · {prices.Buy(seed.Cost)} G por pacote · {prices.Sell(seed.Sale)} G por unidade. " +
            $"{(seed.FromWon ? "Won" : "Supermercado")} · {seed.Days} noites" +
            (seed.Repeat > 0 ? $" · depois a cada {seed.Repeat} dias" : " · colheita única"));
        if (!Unlocked(input, seed))
            Note(body, "Semente especial. Exige 100 vendas de cada uma das outras quatro culturas da estação ou um pacote em estoque.");
        Note(body, "Desenho do canteiro · clique para ligar ou desligar cada muda.");
        var pattern = Row(body, 3);
        // Os nove bits representam as mudas de um lote de 3 × 3, em ordem de leitura.
        for (int bit = 0; bit < 9; bit++)
        {
            int flag = 1 << bit;
            bool included = (plantingMask & flag) != 0;
            Link(pattern, included ? "●" : "·", () => Act(() => plantingMask ^= flag), included);
        }
        Link(body, selectedBed == null ? "Inserir neste canto" : "Redesenhar o canteiro escolhido", () => Act(() =>
        {
            // Ao redesenhar, preserve a origem do lote mesmo se o jogador selecionou uma muda interna.
            int origin = selectedBed?.Origin ?? plantingCell;
            editor.Put(origin, plantingSeed, plantingMask, selectedBed);
            plantingCell = editor.Layout.Beds[^1].Cells().First();
        })).IsEnabled = plantingMask != 0;
        Note(body, "Limites para o próximo recálculo", 16);
        Note(body, $"Até {BedCount(layout.MaxBeds)} · poupar {layout.CashReserve:N0} G");
        var limits = Row(body, 4);
        foreach (int step in new[] { -5, -1, 1, 5 })
            Link(limits, $"{step:+0;-0} lotes", () => Change(layout with { MaxBeds = Math.Clamp(layout.MaxBeds + step, 1, 125) }));
        var reserve = Row(body, 4);
        foreach (int step in new[] { -1000, -100, 100, 1000 })
            Link(reserve, $"{step:+0;-0} G", () => Change(layout with { CashReserve = Math.Clamp(layout.CashReserve + step, 0, 9999999) }));
        Note(body, "Pacotes e colheitas", 17);
        foreach (var group in layout.Beds.GroupBy(b => b.Seed))
        {
            var c = Crop(group.Key);
            int stocked = input.Seeds?.GetValueOrDefault(c.Seed) ?? 0;
            int count = group.Count(), need = Math.Max(0, count - stocked);
            var dates = Enumerable.Range(0, c.Harvests(input.Day)).Select(i => input.Day + c.Days + i * c.Repeat);
            Note(body, $"{c.Name} · {count} {(count == 1 ? "pacote" : "pacotes")} · comprar {need} por {need * prices.Buy(c.Cost):N0} G" +
                $" · {(c.FromWon ? "Won" : "Supermercado")} · dias {string.Join(", ", dates)}");
        }
        Note(body, PlantingNotes[(int)layout.Strategy]);
        Note(body, "Estimativas para uma semeadura, rega diária e venda de todo o excedente. A carga conta casas regadas em dias secos. Chuva, lojas fechadas, perdas e replantios mudam o resultado.");
        if (input.Seeds == null) Note(body, "Estoque de sementes desconhecido. Custos consideram a compra de todos os pacotes.");
        if (input.Shipped == null) Note(body, "Vendas acumuladas indisponíveis. A meta de variedade começa em zero.");
        if (input.Linked)
        {
            if (plantingSaved?.Active is { } selected)
                Note(body, $"Na Jornada · {Names[(int)selected.Layout.Strategy]} · {DateLabel(selected.Date)}");
            var save = Row(body, 2);
            Link(save, "Salvar rascunho", () => Act(() => PublishPlanting(false, false)));
            Link(save, "Usar na Jornada", () => Act(() => PublishPlanting(true, false))).IsEnabled = resultNow.Valid;
            if (plantingSaved?.Active != null)
                Link(body, "Retirar previsões da Jornada", () => Act(() => PublishPlanting(false, true)));
            Link(body, "Descartar alterações do rascunho", () => Act(() =>
            {
                plantingEditor = new(plantingSaved?.Draft ?? Calculate(input, StartingLayout(input), AgricultureStrategy.Balanced));
                plantingMove = null;
            }));
        }
    }

    /// <summary>Apresenta estimativas de produção, rega e saldo com as restrições da simulação atual.</summary>
    private static void PlantingSummary(Panel panel, AgricultureResult result)
    {
        if (result.First > 0)
        {
            var amount = IntegratedWindow.Label($"Lucro estimado · {result.Profit:N0} G", 18,
                result.Profit < 0 || !result.Valid ? Brushes.LightSalmon : Brushes.PaleGreen);
            amount.FontWeight = FontWeights.SemiBold;
            panel.Children.Add(amount);
            Note(panel, $"Receita {result.Revenue:N0} G · custo {result.Cost:N0} G");
            string period = result.First == result.Last ? $"no dia {result.First}" : $"do dia {result.First} ao {result.Last}";
            Note(panel, $"Colheita {period} · reserva de {result.ReserveUnits} {(result.ReserveUnits == 1 ? "unidade" : "unidades")} " +
                $"· regar {result.Waterings:N0} casas ao longo de {result.Visits} dias.");
        }
        foreach (var warning in result.Issues.Take(3)) Note(panel, warning);
    }

    /// <summary>Representação interativa da grade do plano. Converte o clique em posição no terreno.</summary>
    private sealed class PlanningMap : FrameworkElement
    {
        private readonly AgricultureInput input;
        private readonly AgricultureLayout layout;
        private readonly int selected, left, top, columns, rows;
        private readonly Action<int> choose;
        private static readonly Brush[] Colors =
            [Brushes.PaleGreen, Brushes.SandyBrown, Brushes.MediumSeaGreen, Brushes.Salmon, Brushes.MediumPurple];

        /// <summary>Centraliza a ampliação de 13 × 8 na seleção e limita o recorte às bordas da área cultivável.</summary>
        internal PlanningMap(AgricultureInput input, AgricultureLayout layout, bool zoom, int selected, Action<int> choose)
        {
            this.input = input;
            this.layout = layout;
            this.selected = selected;
            this.choose = choose;
            columns = zoom ? 13 : FarmOverlay.Columns;
            rows = zoom ? 8 : FarmOverlay.Rows;
            left = Math.Clamp(selected % FarmOverlay.Columns - columns / 2, 0, FarmOverlay.Columns - columns);
            top = Math.Clamp(selected / FarmOverlay.Columns - rows / 2, 0, FarmOverlay.Rows - rows);
            Focusable = false;
            Cursor = Cursors.Cross;
            Height = 235;
            Margin = new Thickness(4);
            System.Windows.Automation.AutomationProperties.SetName(this, "Mapa da simulação da fazenda");
        }

        /// <summary>
        /// Mapeia o ponteiro para uma célula usando o mesmo deslocamento e escala da renderização.
        /// </summary>
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            var p = e.GetPosition(this);
            if (p.X < 0 || p.Y < 0 || p.X >= ActualWidth || p.Y >= ActualHeight) return;
            e.Handled = true;
            choose((top + (int)(p.Y * rows / ActualHeight)) * FarmOverlay.Columns + left + (int)(p.X * columns / ActualWidth));
        }

        /// <summary>
        /// Distingue solo ocupado, passagens e canteiros protegidos sem modificar o terreno lido.
        /// </summary>
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth / columns, h = ActualHeight / rows;
            // Indexe os canteiros pelo número da célula na fazenda inteira. A ampliação só muda
            // a faixa desenhada, por isso a seleção permanece na mesma posição ao alternar o zoom.
            var cells = new AgricultureBed?[AgriculturePlanner.Size];
            foreach (var bed in layout.Beds)
                foreach (var cell in bed.Cells()) cells[cell] = bed;
            var passage = layout.Corridors.ToHashSet();
            var manual = new Pen(Brushes.LightYellow, 1.4);
            var active = new Pen(Brushes.White, 2);
            var outer = new Pen(Brushes.Black, 4);
            dc.DrawRectangle(Brushes.SaddleBrown, null, new Rect(RenderSize));
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                int i = (row + top) * FarmOverlay.Columns + left + col;
                var bed = cells[i];
                var rect = new Rect(col * w + 0.5, row * h + 0.5, Math.Max(0, w - 1), Math.Max(0, h - 1));
                // O vermelho destaca conflitos entre o rascunho protegido e uma ocupação real do campo.
                var fill = !input.Available[i] ? bed == null ? Brushes.DimGray : Brushes.Crimson :
                    bed != null ? Colors[(bed.Seed - 0x22) % 5] : passage.Contains(i) ? Brushes.SteelBlue : Brushes.Sienna;
                dc.DrawRectangle(fill, bed?.Locked == true ? manual : null, rect);
                if (i == selected)
                {
                    dc.DrawRectangle(null, outer, rect);
                    dc.DrawRectangle(null, active, rect);
                }
            }
        }
    }
}
