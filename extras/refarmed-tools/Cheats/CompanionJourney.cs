using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Refarmed.Tools.Cheats.IntegratedWindow;
using static Refarmed.Tools.Cheats.JourneyBook;
using static Refarmed.Tools.Cheats.JourneyPlanner;
using static Refarmed.Tools.JourneyHistory;

namespace Refarmed.Tools.Cheats;

// Ciclo de vida da Jornada. O histórico persiste entre sessões e a leitura retrata apenas a partida atual.
internal sealed partial class Companion
{
    private JourneyStore journeyStore = new(Path.Combine(Desktop.DesktopUi.Storage,"journeys.sqlite3"));
    // O histórico pertence à Jornada escolhida. A amostra e o plano ficam indisponíveis
    // durante transições do jogo sem descartar as marcações persistidas.
    private JourneyHistory? journal;
    private JourneySnapshot? snapshot;
    private DailyPlan plan = new([],[]);
    private Dictionary<string,GameSession.VillagerReading> locations = [];
    private long nextJourneyRead, lastRestore;
    private string journeyView="Hoje", focusKey="", selectedPerson="Karen", section="Geral";
    private string readingError="", writeError="", searchText="";
    private int comparisonDay;
    private string comparisonRoute="Normal";
    private bool readingJourney, refreshingJourney;
    private (JourneySnapshot Preview, GiftPlan[] Items, long Restore)? batchPreview;
    // Há no máximo uma gravação pendente. O marcador dirty também registra mudanças
    // feitas enquanto o banco ainda recebe o conteúdo anterior.
    private Task<string>? saving;
    private bool dirty;
    private readonly Dictionary<string,double> journeyScroll=[];
    private readonly HashSet<string> sessionReveals=[];
    private long giftSentAt;
    private int lastPlanHash;
    private bool hasPlan;
    /// <summary>Converte o índice de dia iniciado em zero em anos de quatro estações com trinta dias cada.</summary>
    private static string DateLabel(int d) => d<0 ? "Sem leitura" : $"{d%30+1} de {SeasonName(d/30%4)} · Ano {d/120+1}";
    /// <summary>Formata os pontos da Jornada com os separadores usados na versão brasileira.</summary>
    private static string Score(int n) => n.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));

    /// <summary>
    /// Serializa uma versão estável do histórico antes da gravação em segundo plano. Falhas mantêm alterações
    /// pendentes.
    /// </summary>
    private void SaveHistory(bool wait=false)
    {
        if (saving is not null && (wait || saving.IsCompleted))
        {
            writeError=saving.GetAwaiter().GetResult();
            saving=null;
            if (writeError.Length>0) { dirty=true; if(!wait) return; }
        }
        if (journal==null || !dirty || saving!=null) return;
        dirty=false;
        // Capture os dados na interface. A tarefa recebe uma string e não percorre coleções
        // que o usuário ou uma leitura do jogo ainda podem modificar.
        string id=journal.Id, json=JsonSerializer.Serialize(journal);
        var store=journeyStore;
        saving=Task.Run(()=>
        {
            try { store.Save(id,json); return ""; }
            catch (Exception ex) when (Expected(ex) || ex is DllNotFoundException)
            { return "Alterações não salvas · "+ex.Message; }
        });
        if (wait && saving!=null)
        {
            writeError=saving.GetAwaiter().GetResult();
            saving=null;
            dirty=writeError.Length!=0;
        }
    }

    /// <summary>
    /// Espera a gravação do perfil ativo antes de liberar as leituras e referências da partida.
    /// </summary>
    private void DisconnectJourney()
    {
        ClearQuickNavigation();
        if (journal!=null && snapshot!=null) dirty=true;
        SaveHistory(true);
        // Se a gravação falhou, mantenha a referência para permitir nova tentativa antes de trocar o histórico.
        if (writeError.Length==0) journal=null;
        else { status.Text=writeError; readingJourney=false; }
        snapshot=null;
        journeyGeneration++;
        journeySummary=null;
        pendingExpanded=showUncertain=false;
        locations.Clear();
        sessionReveals.Clear();
        batchPreview=null;
        hasPlan=false;
        plan=new([],[]);
        readingJourney=false;
        journeyScroll.Clear();
        dailyRows.Clear();
        agendaOffset=backlogPage=0;
        economyPage=0;
        focusKey="";
        integrated?.Advise("Escolher Jornada","Selecione o histórico desta partida.");
    }

    /// <summary>
    /// Abre o histórico solicitado depois de garantir que mudanças da Jornada anterior não serão perdidas.
    /// </summary>
    private void StartJourney(JourneyHistory h)
    {
        // A lista de históricos é uma fotografia do SQLite. A sessão aberta pode ter
        // observado outro dia ou feito uma marcação enquanto essa lista estava visível.
        if (journal?.Id==h.Id)
        {
            if (readingJourney) { JourneyPage("Hoje"); return; }
            h=journal;
        }
        if (journal!=null) DisconnectJourney();
        if (writeError.Length>0) { DrawJourney(); return; }
        ClearQuickNavigation();
        journal=h;
        journeyGeneration++;
        readingJourney=true;
        lastRestore=game?.JourneyRestores??0;
        nextJourneyRead=0;
        readingError="";
        comparisonRoute=h.Route;
        dirty=true;
        SaveHistory();
        JourneyTick();
        JourneyPage("Hoje");
    }

    /// <summary>
    /// Confere identidade da fazenda, restaurações e evidências do dia antes de atualizar o plano do
    /// assistente.
    /// </summary>
    private void JourneyTick()
    {
        if (journal==null || !readingJourney || Environment.TickCount64<nextJourneyRead) return;
        nextJourneyRead=Environment.TickCount64+250;
        if (saving!=null || writeError.Length==0)
        {
            SaveHistory();
            if (writeError.Length!=0)
            {
                integrated?.Advise("Histórico não salvo",writeError);
                integrated?.SetStatus("Histórico não salvo. "+writeError);
                if (integratedTab=="Jornada") DrawJourney(true);
            }
        }
        if (giftSentAt!=0 && pendingLive==null) giftSentAt=0;
        // O prazo serve apenas para avisar o jogador. Reenviar o lote sem confirmação poderia duplicar presentes.
        if (giftSentAt!=0 && Environment.TickCount64-giftSentAt>5000)
        {
            integrated?.SetStatus("Sem confirmação. Confira a mochila. A rodada não será reenviada.");
            giftSentAt=0;
        }
        try
        {
            var target=IntegratedGameSession();
            if (target?.JourneyAtTitle==true)
            {
                DisconnectJourney();
                if (integratedTab=="Jornada") JourneyPage("Jornadas");
                return;
            }
            if (target==null) { MissingReading("Perfil não validado. Consulta offline disponível."); return; }
            if (profile?.CanUseJourney!=true)
            {
                MissingReading("Esta build ainda não tem leitura validada para a Jornada.");
                return;
            }
            var s=target.ReadJourneyWithLocations(true,out var readings);
            if (s==null) { MissingReading("Aguardando uma leitura estável da partida."); return; }
            if (journal.FarmToken.Length!=0 && journal.FarmToken!=s.FarmToken)
            {
                MissingReading("Fazenda diferente. Escolha o histórico correto em Jornadas.");
                if(integratedTab=="Jornada" && journeyView!="Jornadas") JourneyPage("Jornadas");
                return;
            }
            if(journal.LastBuild!=profile.Definition.BuildId)
            {
                journal.LastBuild=profile.Definition.BuildId;
                dirty=true;
            }
            // Mostre localizações do mesmo minuto da amostra usada pelo planejador.
            var places=new Dictionary<string,GameSession.VillagerReading>();
            if (readings!=null)
                foreach (var p in VillagerOverlay.People)
                    if (readings.TryGetValue(p.Id,out var r) && r.Minute==s.Minute) places[p.Name]=r;
            bool restored=target.JourneyRestores!=lastRestore && journal.Date>=0;
            lastRestore=target.JourneyRestores;
            if (restored || snapshot?.Day!=s.Day || snapshot.Season!=s.Season || snapshot.Year!=s.Year)
                batchPreview=null;
            // Inclua aqui toda entrada que possa alterar uma recomendação. Leituras repetidas evitam
            // reconstruir o plano.
            var hash=new HashCode();
            hash.Add((journal.Id,journal.Route,journal.Faithful,s.Options));
            if(integratedTab=="Jornada" && journeyView=="Economia") hash.Add(OptionsPending(s.Options));
            hash.Add((s.Year,s.Season,s.Day,s.Minute,s.Weather,s.Weekday,s.Money,s.Stamina,s.Fatigue));
            hash.Add((s.ToWater,s.ToHarvest,s.FarmScore,s.Recipes,s.Berries,s.MysticBerry,s.Married,s.Engaged,s.BagToken));
            hash.Add((s.FreeSlots,s.Capacity,s.InventoryComplete,s.PlayerBirthdayDay,s.PlayerBirthdaySeason,s.Tomorrow));
            foreach(var v in s.Affection) hash.Add(v);
            foreach(var v in s.Values) hash.Add(v);
            foreach(var v in s.Facts) hash.Add(v);
            foreach(var v in s.Storage) hash.Add(v);
            foreach(var v in s.Bag) hash.Add(v);
            foreach(var v in places) hash.Add(v);
            int fingerprint=hash.ToHashCode();
            // A comparação vale dentro desta sessão. Uma restauração exige revisão mesmo com valores idênticos.
            if (!restored && hasPlan && fingerprint==lastPlanHash) return;
            lastPlanHash=fingerprint;
            hasPlan=true;
            locations=places;
            // Ao voltar no tempo, comparar a nova leitura com a do futuro criaria falsas confirmações de
            // tarefas.
            var previous=restored ? null : snapshot;
            snapshot=s;
            readingError="";
            bool newDay=journal.Date!=DayIndex(s.Year,s.Season,s.Day);
            // Cada observador atualiza o histórico. A atribuição com OU lógico executa os três,
            // mesmo que um anterior já tenha detectado mudanças.
            dirty|=journal.Observe(s,restored);
            dirty|=JourneyRoutine.Observe(journal,s,previous);
            dirty|=JourneyFaithful.Observe(journal,s);
            if (newDay || previous==null)
            {
                journeyGeneration++;
                pendingExpanded=showUncertain=false;
                // Não troque o dia de uma comparação aberta, mesmo após recuperar uma leitura.
                if (journeyView!="Roteiro" || integratedTab!="Jornada")
                {
                    comparisonRoute=journal.Route;
                    comparisonDay=Math.Clamp(journal.Date,0,JourneyRoutes.Days(comparisonRoute)-1);
                }
                if (newDay)
                {
                    agendaOffset=backlogPage=0;
                    journeyScroll.Clear();
                    // A tarefa e a rodada de presentes dependem do dia em que o jogador abriu a página.
                    if(journeyView is "Tarefa" or "Confirmar") journeyView="Hoje";
                    if(integratedTab=="Jornada" && integrated!=null) integrated.PageOffset=0;
                }
            }
            Replan(refreshContext:newDay || previous==null);
            if (restored) integrated?.SetStatus("Estado carregado. Confira a revisão das marcações.");
        }
        catch (Exception ex) when (Expected(ex)) { MissingReading(ex.Message); }
    }

    /// <summary>
    /// Sinaliza uma leitura incompleta e impede que o último estado seja apresentado como informação atual.
    /// </summary>
    private void MissingReading(string reason)
    {
        bool changed=snapshot!=null || readingError!=reason;
        if (changed) journeyGeneration++;
        journeySummary=null;
        snapshot=null;
        hasPlan=false;
        readingError=reason;
        batchPreview=null;
        plan=new([],[]);
        locations.Clear();
        integrated?.Advise("Jornada · aguardando a partida",reason);
        if (changed && integratedTab=="Jornada") DrawJourney(true);
    }

    /// <summary>Recalcula as tarefas e os presentes, preservando as consultas que o jogador está lendo.</summary>
    private void Replan(bool user=false,bool refreshContext=false)
    {
        if (journal is { } h && snapshot is { } s)
        {
            plan=Build(h,s,locations);
            journeySummary=JourneySummary.From(h,plan);
            var next=journeySummary.Next;
            var deadline=next is { End:>=0 } ? $"Até {JourneyTime(next.End)} · " : "";
            int reviews=h.Done.Values.Count(v=>v.Review);
            string info=h.Faithful ? $"{h.Route} · Fiel · {journeySummary.Progress}" :
                $"{h.Route} · {PanelCatalog.FormatTime((uint)s.Minute,integratedClock24)} · {journeySummary.Progress} · {h.Peaks.Count}/5 recordes";
            integrated?.Advise(deadline+journeySummary.Headline,
                writeError.Length>0 ? writeError : info+(reviews>0 ? $" · {reviews} para revisar" : ""));
            if (user) nextIntegratedRefresh=0;
        }
        if (user) { dirty=true; writeError=""; }
        if (writeError.Length==0) SaveHistory();
        // Listas com filtros e consultas permanecem abertas entre leituras. Uma edição explícita
        // pode atualizar a página imediatamente para mostrar o resultado ao usuário.
        if (integratedTab=="Jornada" && (user || refreshContext || journeyView is not ("Pessoas" or "Metas" or "Roteiro" or "Eventos" or "Jornadas" or "Preferências" or "Itens")))
            DrawJourney(true);
    }

    /// <summary>
    /// Diferencia a abertura normal, o retorno de um editor e o acesso direto à tarefa em destaque.
    /// </summary>
    private void OpenJourney(string tab)
    {
        if (tab=="Voltar à Jornada") { JourneyPage(journeyView); return; }
        if (tab=="Recomendação" && journal!=null && plan.Next(journal) is { } task)
        {
            taskSource="Hoje";
            focusKey=task.Key;
            JourneyPage("Tarefa");
        }
        else
        {
            // Voltar pela aba principal sempre mostra o seletor. Voltar de uma ficha conserva o ponto de leitura.
            journeyScroll.Remove("Hoje");
            JourneyPage(journal==null ? "Jornadas" : "Hoje");
        }
    }
    /// <summary>
    /// Abre a ficha individual a partir da enciclopédia ou da seleção de um cartão no mapa social.
    /// </summary>
    private void OpenPerson(string name)
    {
        selectedPerson=name;
        section="Geral";
        JourneyPage("Ficha");
    }
    /// <summary>Muda a seção ativa da Jornada mantendo separada a navegação principal do aplicativo.</summary>
    private void JourneyPage(string page)
    {
        ManualNavigation();
        if (integrated is null) return;
        RememberJourneyQuery();
        if (integratedTab=="Jornada") journeyScroll[journeyView]=page=="Hoje" && journeyView=="Hoje" ? 0 : integrated.PageOffset;
        integratedTab="Jornada";
        if (journal==null && page is ("Hoje" or "Atrasos" or "Progresso" or "Rotina" or "Metas")) page="Jornadas";
        if(page!=journeyView) searchText="";
        journeyView=page;
        DrawJourney();
    }

    /// <summary>Cria ações de navegação com destaque para a opção atual da Jornada.</summary>
    private static Button Link(Panel body,string text,Action click,bool selected=false)
    {
        var b=Button(text,click);
        b.Tag=selected;
        body.Children.Add(b);
        return b;
    }
    /// <summary>Acrescenta uma explicação sem ação ao painel da Jornada.</summary>
    private static void Note(Panel body,string text,double size=14) => body.Children.Add(Label(text,size));
    /// <summary>Agrupa botões relacionados em colunas uniformes que se ajustam à largura do painel.</summary>
    private static UniformGrid Row(Panel body,int columns)
    {
        var grid=new UniformGrid { Columns=columns };
        body.Children.Add(grid);
        return grid;
    }
    /// <summary>Apresenta progresso em relação ao máximo do indicador correspondente.</summary>
    private static void Meter(Panel body,string label,int value,int total)
    {
        Note(body,label);
        body.Children.Add(new ProgressBar { Minimum=0,Maximum=Math.Max(total,1),Value=value,Height=7,
            Foreground=Brushes.YellowGreen,Background=Brushes.SaddleBrown,BorderThickness=new Thickness(0),Margin=new Thickness(4,0,4,6) });
    }
    /// <summary>
    /// Recompõe a página ativa e os avisos de leitura ou gravação, conservando a rolagem quando solicitado.
    /// </summary>
    private void DrawJourney(bool retain=false)
    {
        // Inicializar um controle pode disparar um evento de seleção. Evite reconstruir
        // a página durante sua própria montagem e solte a trava no bloco finally.
        if (integrated==null || refreshingJourney) return;
        refreshingJourney=true;
        try
        {
            double offset=retain ? integrated.PageOffset : journeyView is "Hoje" or "Pessoas" or "Eventos" ? journeyScroll.GetValueOrDefault(journeyView) : 0;
            var pageTitle=journeyView switch
            {
                "Ficha" => selectedPerson, "Jornadas" => "Históricos", "Atrasos" => "Pendências",
                _ => journeyView
            };
            var body=PrepareIntegratedPage("Jornada · "+pageTitle);
            if (journal is { } active && journeyView is ("Hoje" or "Rotina"))
                DrawJourneyMode(body,active);
            DrawJourneyNavigation(body);
            if (writeError.Length>0)
            {
                Note(body,writeError);
                Link(body,"Tentar salvar novamente",()=>{ dirty=true; SaveHistory(true); DrawJourney(); });
            }
            if(journal is { } j && j.Done.Values.Any(v=>v.Review) && journeyView!="Revisão")
                Link(body,"Revisar após carregar",()=>JourneyPage("Revisão"));
            if (readingError.Length>0 && journal!=null) Note(body,readingError);
            switch (journeyView)
            {
                case "Preferências" when journal!=null: SelectRoute(body,journal); break;
                case "Jornadas": Profiles(body); break;
                case "Pessoas": PersonList(body); break;
                case "Ficha": PersonDetails(body); break;
                case "Itens": ItemSearch(body); break;
                case "Item": GiftDetails(body); break;
                case "Roteiro": Compare(body); break;
                case "Eventos": EventList(body); break;
                case "Evento": EventDetails(body); break;
                case "Agenda": Agenda(body); break;
                case "Economia": EconomyView(body); break;
                case "Progresso" when journal!=null: ProgressView(body,journal); break;
                case "Revisão" when journal!=null: Review(body,journal); break;
                case "Metas" when journal!=null: Objectives(body,journal); break;
                case "Presentes": GiftRound(body); break;
                case "Confirmar": ConfirmRound(body); break;
                case "Tarefa" when journal!=null: TaskDetails(body,journal); break;
                case "Hoje" when journal!=null: Checklist(body,journal); break;
                case "Rotina" when journal!=null: Checklist(body,journal,true); break;
                case "Atrasos" when journal!=null: Backlog(body,journal); break;
                default: Profiles(body); break;
            }

            if (offset>0) integrated.PageOffset=offset;
        }
        finally { refreshingJourney=false; }
    }

    /// <summary>
    /// Permite retomar um histórico específico ou iniciar outro com o nível de roteiro escolhido.
    /// </summary>
    private void Profiles(StackPanel body)
    {
        Note(body,"Escolha o histórico desta partida. Cada Jornada tem um código próprio. Ao trocar de diário, selecione o histórico correspondente.");
        if (journal!=null)
        {
            Link(body,"Modo e detonado · "+journal.Route+" · "+ModeName(journal),()=>JourneyPage("Preferências"));
            Link(body,"Desvincular · "+journal.Id[..6],()=>{DisconnectJourney(); DrawJourney();});
        }
        try
        {
            var profiles=journeyStore.Load();
            if (journeyStore.Warning!=null) Note(body,journeyStore.Warning);
            foreach(var h in profiles)
                Link(body,$"Retomar {h.Route} · {h.Id[..6]} · {DateLabel(h.Date)}",()=>StartJourney(h),journal?.Id==h.Id);
        }
        catch(Exception e) when(Expected(e) || e is DllNotFoundException) { Note(body,"Histórico indisponível · "+e.Message); return; }
        Note(body,"Criar nova Jornada",18);
        var choice=Row(body,2);
        Link(choice,"Adaptativa",()=>{creatingFaithful=false;DrawJourney(true);},!creatingFaithful);
        Link(choice,"Fiel ao detonado",()=>{creatingFaithful=true;DrawJourney(true);},creatingFaithful);
        Note(body,"Escolha o modo acima e o detonado abaixo.",13);
        var row=Row(body,2);
        foreach (string name in JourneyRoutes.Names)
            Link(row,name+" · "+JourneyRoutes.Days(name)+" dias",()=>StartJourney(new(){ Route=name,Faithful=creatingFaithful,RouteVersion="2.3.0" }));
    }

    // Só as linhas da última lista podem ser reaproveitadas. O texto inclui a origem da
    // confirmação e o prazo. Mudanças de destaque, revisão ou conclusão recriam a linha.
    private readonly record struct RowKey(DailyTask Task, string Text, bool Done, bool Featured);
    private Dictionary<RowKey, DockPanel> dailyRows = [];
    private long dailyGeneration = -1;

    /// <summary>
    /// Organiza tarefas por situação e separa os cuidados diários da visão completa do roteiro.
    /// </summary>
    private void Checklist(StackPanel body,JourneyHistory h,bool routine=false)
    {
        if (snapshot==null || journeySummary is null) { Note(body,"Abra uma partida para atualizar o checklist."); return; }
        Note(body,$"{DateLabel(h.Date)} · {PanelCatalog.FormatTime((uint)h.Minute,integratedClock24)} · {h.Id[..6]}",13);
        if (journeySummary.Finished) { FinalBalance(body,h); PastPanel(body,h); return; }
        if (h.Date>=JourneyRoutes.Days(h.Route)) Note(body,"Fim do roteiro. O Aurora continua sugerindo metas.");
        var previousRows = dailyRows;
        dailyRows = [];
        if (dailyGeneration != journeyGeneration) previousRows.Clear();
        dailyGeneration = journeyGeneration;
        var chores=plan.Tasks.Where(t=>t.Routine).ToList();
        bool Dismissed(DailyTask t)=>t.Routine && !h.IsDone(t.Key) && h.Skipped.Contains(t.Key);
        int finished=chores.Count(t=>t.Automatic || h.IsDone(t.Key));
        int skipped=chores.Count(Dismissed);
        // A tarefa em destaque conserva o mesmo comando de conclusão das demais.
        // Ela só aparece uma vez e vem antes dos filtros e do resumo da rotina.
        var first = routine ? null : plan.Tasks.FirstOrDefault(t => !Dismissed(t) && !t.Automatic && !h.IsDone(t.Key) && !t.Later);
        if (first != null)
        {
            TaskRow(first, true);
            if (Layout.Style.Theme == AuroraStyle.Focus)
            {
                Link(body, showFullDay ? "Recolher lista" : "Ver todas as tarefas", () => { showFullDay = !showFullDay; DrawJourney(true); });
                if (!showFullDay) return;
            }
        }
        if (h.Faithful)
        {
            if (routine && chores.Count==0) Note(body,"O detonado não indica tarefas recorrentes para esta data.");
            if (!routine)
            {
                if (journeySummary.Total>0) Meter(body,journeySummary.Progress,journeySummary.Done,journeySummary.Total);
                else Note(body,journeySummary.Headline);
                if(skipped>0) Link(body,$"Rotina · {skipped} dispensadas",()=>JourneyPage("Rotina"));
            }
        }
        else
        {
            var filters=Row(body,3);
            Link(filters,"Rotina",()=>JourneyPage("Rotina"),routine);
            Link(filters,"Pendências",()=>JourneyPage("Atrasos"));
            Link(filters,"+ Objetivo",()=>JourneyPage("Metas"));
            if(!routine) Link(body,"Economia · "+Score(snapshot.Money)+" G"+(snapshot.Options.HardMode ? " · Difícil" : ""),()=>JourneyPage("Economia"));
            if (chores.Count>skipped)
                Meter(body,$"Rotina de hoje · {finished}/{chores.Count-skipped}"+(skipped>0 ? $" · {skipped} dispensadas" : ""),finished,chores.Count-skipped);
            if(h.SkippedDays>0) Note(body,h.SkippedDays==1 ? "Um dia sem leitura. Veja o roteiro em Pendências." :
                $"{h.SkippedDays} dias sem leitura. Veja o roteiro em Pendências.",13);
            if (snapshot.ToWater==null) Note(body,"Volte ao campo para conferir a rega e a colheita.",13);
        }
        // As ações dispensadas continuam acessíveis em Rotina para que o usuário possa reincluí-las.
        var displayed=routine ? chores : plan.Tasks.Where(t=>t.Key != first?.Key && !Dismissed(t));
        foreach (var group in displayed.GroupBy(t=>Dismissed(t) ? "Dispensadas hoje" : t.Automatic || h.IsDone(t.Key) ? "Concluídas" :
            t.Later ? routine ? "Opcionais ou adiadas" : "Aguardar ou revisar" : "Agora").OrderBy(g=>g.Key=="Agora" ? 0 : g.Key=="Concluídas" ? 2 : 1))
        {
            Note(body,group.Key,18);
            foreach (var t in group) TaskRow(t, false);
        }

        void TaskRow(DailyTask t, bool featured)
        {
            bool done = t.Automatic || h.IsDone(t.Key);
            string state = t.Automatic ? "Jogo · " : h.Done.GetValueOrDefault(t.Key)?.Review == true ? "Revisar · " :
                done ? "Manual · " : JourneyFaithful.CheckPart(h,t.Key) ? "Conferir · " : "";
            string caption = (featured ? "Agora · " : "") + state + (WindowLabel(t.Start,t.End) + " " + t.Title).Trim();
            var key = new RowKey(t, caption, done, featured);
            if (!previousRows.Remove(key, out var line) || line.Parent != null || line.IsMouseCaptureWithin)
            {
                line = new DockPanel();
                // Cada novo plano instancia tarefas equivalentes. A ação consulta a instância
                // exibida agora para manter a verificação de identidade de ToggleDaily.
                var check = Button(done ? "✓" : "○", () =>
                {
                    if (line.Parent == body && line.Tag is DailyTask current) ToggleDaily(h, current);
                });
                check.Width = 38;
                check.Tag = done;
                check.IsEnabled = !t.Automatic;
                check.ToolTip = t.Automatic ? "Confirmado pelo jogo nesta Jornada" : t.Key.Contains("/gift/") ?
                    "Confirmar ou desfazer entrega do presente" : "Marcar ou desfazer manualmente";
                line.Children.Add(check);
                Link(line, caption, () =>
                {
                    if (line.Parent != body || journal != h || line.Tag is not DailyTask current) return;
                    taskSource = journeyView;
                    focusKey = current.Key;
                    JourneyPage("Tarefa");
                }, featured);
            }
            line.Tag = t;
            dailyRows[key] = line;
            body.Children.Add(line);
        }
        if(routine) Link(body,"Ver todas as tarefas de hoje",()=>JourneyPage("Hoje"));
        else if (h.Faithful) { FaithfulNotes(body,h); PastPanel(body,h); }
        else Link(body,"Ver casamento",()=>JourneyPage("Progresso"));
    }

    private bool showFullDay;
    private string taskSource="Hoje";
    private int backlogPage;
    /// <summary>Expõe prazo original, possibilidade de retomada e opções de revisão de metas atrasadas.</summary>
    private void Backlog(StackPanel body,JourneyHistory h)
    {
        if (snapshot==null) { Note(body,"Abra a partida para atualizar os atrasos."); return; }
        if (h.Faithful) { PastPanel(body,h); Link(body,"Voltar ao dia",()=>JourneyPage("Hoje")); return; }
        var pending=JourneyReschedule.Schedule(h,snapshot).Pending;
        Note(body,$"{pending.Count} etapas para conferir · {h.Route}",17);
        Note(body,"A rotina recomeça diariamente. Metas recuperáveis entram na agenda. Datas fixas continuam no calendário original.",13);
        if (pending.Count==0) { Link(body,"Voltar ao dia",()=>JourneyPage("Hoje")); return; }
        const int size=6;
        int pages=(pending.Count+size-1)/size;
        // Outra leitura pode ter confirmado itens da última página enquanto a lista estava aberta.
        backlogPage=Math.Clamp(backlogPage,0,pages-1);
        var controls=Row(body,3);
        Link(controls,"‹",()=>{backlogPage--; DrawJourney();}).IsEnabled=backlogPage>0;
        Note(controls,$"{backlogPage+1} / {pages}");
        Link(controls,"›",()=>{backlogPage++; DrawJourney();}).IsEnabled=backlogPage+1<pages;
        foreach(var entry in pending.Skip(backlogPage*size).Take(size))
        {
            var g=entry.Goal;
            string when=entry.Date is int d ? d==h.Date ? "Hoje" : DateLabel(d) : "Revisar";
            Note(body,when+" · "+(g.Spoiler ? "Etapa especial" : g.Title),16);
            Note(body,$"Prazo original · {DateLabel(DayIndex(g.Year,g.Season,g.EndDay))}\n"+entry.Reason,13);
            var row=Row(body,2);
            Link(row,"Ver original",()=>
            {
                comparisonRoute=h.Route;
                comparisonDay=DayIndex(g.Year,g.Season,g.StartDay);
                JourneyPage("Roteiro");
            });
            Link(row,"Já concluí",()=>{if(!h.IsDone(g.Id)) h.Toggle(g.Id,g.Spoiler ? "Etapa especial" : g.Title); Replan(true);});
            Link(body,"Dispensar sem concluir",()=>{h.Skipped.Add(g.Id);Replan(true);});
        }
    }

    /// <summary>Aplica uma marcação do usuário à tarefa do dia e reflete a mudança no plano.</summary>
    private void ToggleDaily(JourneyHistory h,DailyTask task)
    {
        if (snapshot==null || task.Automatic || journal!=h || !plan.Tasks.Any(t=>ReferenceEquals(t,task))) return;
        if (h.Done.GetValueOrDefault(task.Key)?.Review==true) { JourneyPage("Revisão"); return; }
        h.Skipped.Remove(task.Key);
        h.Toggle(task.Key,task.Goal?.Spoiler==true ? "Etapa especial do roteiro" : task.Title);
        // O evento possui uma chave geral e uma tarefa datada. Ao desfazer, preserve
        // uma eventual confirmação feita em outro dia.
        if (task.Event is string id)
        {
            if (h.IsDone(task.Key)) h.Done[id]=h.Done[task.Key];
            else if (h.Done.GetValueOrDefault(id)?.Date==h.Date) h.Done.Remove(id);
        }
        Replan(true);
    }

    /// <summary>Mostra as evidências e ações de uma tarefa, incluindo dispensa para o dia corrente.</summary>
    private void TaskDetails(StackPanel body,JourneyHistory h)
    {
        Link(body,"‹ Checklist",()=>JourneyPage(taskSource));
        // Busque a tarefa pela chave no plano atual. A prioridade pode ter mudado desde o clique.
        var t=plan.Tasks.FirstOrDefault(x=>x.Key==focusKey);
        if (t==null) { Note(body,"A prioridade mudou. Confira a agenda atual."); return; }
        Note(body,t.Title,19);
        Note(body,(WindowLabel(t.Start,t.End)+" "+t.Reason).Trim());
        if (t.Later && t.End>=0 && Clock(h.Minute)>Clock(t.End)) Note(body,"Horário encerrado.");
        if (JourneyFaithful.CheckPart(h,t.Key))
            Note(body,"Há uma confirmação de uma etapa mais ampla. Confira esta parte separadamente.",14);
        if (t.Goal!=null) RouteCard(body,t.Goal,h.Route,false);
        if (t.Person!=null) Link(body,"Abrir ficha de "+t.Person,()=>OpenPerson(t.Person));
        if (t.Event!=null) Link(body,"Abrir evento",()=>OpenEvent(t.Event));
        if (t.Key.EndsWith("/water") || t.Key.EndsWith("/harvest") || t.Key.StartsWith("agri/"))
            Link(body,"Ver fazenda",()=>OpenIntegratedTab("Fazenda"));
        if(t.Routine && !h.IsDone(t.Key) && !t.Automatic)
            Link(body,h.Skipped.Contains(t.Key) ? "Incluir novamente hoje" : "Dispensar só hoje",()=>
            {
                if (journal!=h || !plan.Tasks.Any(row=>ReferenceEquals(row,t))) return;
                if(!h.Skipped.Remove(t.Key)) h.Skipped.Add(t.Key);
                Replan(true);
                JourneyPage(taskSource);
            });
        if (h.Done.GetValueOrDefault(t.Key)?.Review==true)
            Link(body,"Revisar após carregar",()=>JourneyPage("Revisão"));
        else if (!t.Automatic) Link(body,h.IsDone(t.Key) ? "Reabrir" : t.Key.Contains("/gift/") ? "Confirmar entrega" : "Concluir manualmente",()=>ToggleDaily(h,t));
        else if(h.Done.TryGetValue(t.Key,out var mark))
            Note(body,$"Confirmado pelo jogo · {DateLabel(mark.Date)} às {JourneyTime(mark.Minute)}");
        else Note(body,"Objetivo atendido na leitura atual.");
    }

    /// <summary>
    /// Permite revisar confirmações que podem ter perdido validade após carregar um estado anterior.
    /// </summary>
    private void Review(StackPanel body,JourneyHistory h)
    {
        Note(body,"Revisar após carregar. Confirme apenas o que continua válido.");
        long generation=journeyGeneration;
        foreach (var (key,mark) in h.Done.Where(v=>v.Value.Review))
        {
            Note(body,$"{DateLabel(mark.Date)} · {JourneyTime(mark.Minute)} · {mark.Label}");
            // Uma confirmação de um dia futuro não é uma conclusão válida no diário restaurado.
            // Permita remover o registro ou esperar até a data em que a tarefa possa ser revista.
            if (mark.Date>h.Date)
            {
                Note(body,"Registro posterior à data atual. Aguarde a data ou reabra a tarefa.",13);
                Link(body,"Reabrir",()=>{if(!Current(h,generation)) return; h.Done.Remove(key); h.AutoGoals.Remove(key); Replan(true);});
                continue;
            }
            var row=Row(body,2);
            Link(row,"Confirmar",()=>{if(!Current(h,generation)) return; h.Done[key]=new(h.Date,h.Minute,mark.Label); h.AutoGoals.Remove(key); Replan(true);});
            Link(row,"Reabrir",()=>{if(!Current(h,generation)) return; h.Done.Remove(key); h.AutoGoals.Remove(key); Replan(true);});
        }
        Link(body,"Voltar ao dia",()=>JourneyPage("Hoje"));
    }

    /// <summary>Gerencia objetivos avulsos e recorrentes associados ao histórico escolhido.</summary>
    private void Objectives(StackPanel body, JourneyHistory h)
    {
        Note(body,"Escreva sua meta com o mouse. As diárias se renovam a cada manhã.");
        AddVirtualKeyboard(body,value=>searchText=value,searchText);
        var row=Row(body,2);
        foreach(bool repeat in new[]{false,true})
            Link(row,repeat ? "Todos os dias" : "Só hoje",()=>
            {
                if (snapshot==null || string.IsNullOrWhiteSpace(searchText)) { integrated?.SetStatus("Abra a partida e digite um objetivo."); return; }
                h.Personal.Add(new(Guid.NewGuid().ToString("N"),searchText.Trim(),h.Date,repeat));
                searchText="";
                Replan(true);
                JourneyPage("Hoje");
            });
        foreach (var p in h.Personal.Where(p=>p.Repeat || p.Date==h.Date))
            Link(body,"Remover · "+p.Label,()=>{h.Personal.Remove(p); Replan(true);});
    }
}
