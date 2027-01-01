using System.Windows;
using System.Windows.Controls;
using static Refarmed.Tools.Cheats.JourneyPlanner;
using static Refarmed.Tools.JourneyHistory;

namespace Refarmed.Tools.Cheats;

/// <summary>Navegação da Jornada fiel. O seletor altera o diário ativo sem abrir uma janela
/// do Windows, tomar o teclado do jogo ou aplicar um perfil visual.</summary>
internal sealed partial class Companion
{
    private bool creatingFaithful, pendingExpanded, showUncertain;
    private long journeyGeneration;
    private JourneySummary? journeySummary;

    private static string ModeName(JourneyHistory h) => h.Faithful ? "Fiel" : "Adaptativa";

    /// <summary>Os botões antigos podem permanecer na fila do Windows durante uma troca ou restauração.</summary>
    private bool Current(JourneyHistory h,long generation) =>
        journal==h && generation==journeyGeneration && snapshot!=null && readingJourney;

    /// <summary>Deixa os dois modos sempre à vista ao abrir Hoje. Um botão separado escolhe
    /// o detonado, para que o jogador não precise adivinhar que o nome do guia é clicável.</summary>
    private void DrawJourneyMode(StackPanel body, JourneyHistory h)
    {
        JourneyModeBar(body, dual && integrated is { ActualWidth: >= 650 }, h.Route, h.Faithful,
            () => SelectJourney(h, h.Route, false), () => SelectJourney(h, h.Route, true),
            () => JourneyPage("Preferências"));
    }

    /// <summary>Permite conferir os mesmos controles, em tela estreita ou larga, sem ler uma partida.</summary>
    internal static void JourneyModeBar(StackPanel body, bool wide, string route, bool faithful,
        Action adaptive, Action strict, Action change)
    {
        var modes = Row(body, wide ? 3 : 2);
        Link(modes, faithful ? "Adaptativa" : "✓ Adaptativa", adaptive, !faithful)
            .ToolTip = "Incluir sugestões da fazenda e ajustar prazos";
        Link(modes, faithful ? "✓ Fiel ao detonado" : "Fiel ao detonado", strict, faithful)
            .ToolTip = "Seguir apenas o calendário do guia escolhido";
        Link(wide ? modes : body, "Trocar detonado · " + route, change)
            .ToolTip = "Escolher Normal, Expert, Master ou Ultimate";
    }

    private void SelectRoute(StackPanel body, JourneyHistory h)
    {
        Note(body,"Como organizar a Jornada",18);
        var modes=Row(body,2);
        Link(modes,"Adaptativa",()=>SelectJourney(h,h.Route,false),!h.Faithful);
        Link(modes,"Fiel ao detonado",()=>SelectJourney(h,h.Route,true),h.Faithful);
        Note(body,h.Faithful ? "Somente o guia escolhido. Os prazos originais ficam intactos." :
            "O Aurora adapta os prazos, inclui cuidados diários e sugere outras atividades.",14);
        Note(body,"Detonado desta partida",18);
        var routes=Row(body,2);
        foreach (string route in JourneyRoutes.Names)
        {
            string label=route==h.Route ? "✓ "+route : h.OtherRoutes.ContainsKey(route) ? "Retomar "+route : route;
            Link(routes,label,()=>SelectJourney(h,route,h.Faithful),route==h.Route);
        }
        Note(body,"Cada detonado guarda suas marcações. A leitura do jogo confirma as conquistas disponíveis na partida.",13);
        Link(body,"Comparar roteiros sem trocar",()=>JourneyPage("Roteiro"));
        Link(body,"Outras partidas · "+h.Id[..6],()=>JourneyPage("Jornadas"));
        Link(body,"‹ Voltar para hoje",()=>JourneyPage("Hoje"));
    }

    /// <summary>Preserva o histórico em disco antes de trocar o contexto. O primeiro plano
    /// depois da mudança é recalculado inclusive se o relógio da partida estiver parado.</summary>
    private void SelectJourney(JourneyHistory h,string route,bool faithful)
    {
        if (journal!=h) return;
        if (h.Route==route && h.Faithful==faithful) { JourneyPage("Hoje"); return; }
        SaveHistory(true);
        if (writeError.Length>0) { DrawJourney(); return; }
        h.ChangeRoute(route);
        h.Faithful=faithful;
        h.RouteVersion="2.3.0";
        comparisonRoute=route;
        comparisonDay=Math.Clamp(h.Date,0,JourneyRoutes.Days(route)-1);
        agendaOffset=backlogPage=0;
        pendingExpanded=showUncertain=false;
        journeyScroll.Clear();
        batchPreview=null;
        focusKey="";
        journeyGeneration++;
        hasPlan=false;
        dirty=true;
        if (snapshot is { } current)
        {
            JourneyRoutine.Observe(h,current,null);
            JourneyFaithful.Observe(h,current);
        }
        else { plan=new([],[]); journeySummary=null; }
        journeyView="Hoje";
        Replan(true);
        nextJourneyRead=nextIntegratedRefresh=0;
        JourneyPage("Hoje");
    }

    /// <summary>O balanço continua consultável mesmo com tarefas pendentes. Não grava uma
    /// conclusão permanente, pois a partida pode voltar para dentro do intervalo do detonado.</summary>
    private void FinalBalance(Panel body,JourneyHistory h)
    {
        var goals=JourneyFaithful.Objectives(h.Route);
        int done=goals.Count(g=>h.IsDone(g.Id));
        Note(body,"Balanço final · "+h.Route,20);
        Meter(body,$"{done} de {goals.Count} etapas confirmadas",done,goals.Count);
        int late=goals.Count(g=>h.IsDone(g.Id) && h.Done[g.Id].Date>DayIndex(g.Year,g.Season,g.EndDay));
        int dismissed=goals.Count(g=>!h.IsDone(g.Id) && h.Skipped.Contains(g.Id));
        Note(body,$"{late} confirmações após o prazo · {dismissed} etapas dispensadas",13);
        Note(body,"A data indica quando o Aurora recebeu a confirmação. O calendário terminou e você pode continuar jogando.",13);
        Reveal(body,"closing/"+h.Route,"orientações finais do autor",FaithfulCatalog.Closing(h.Route));
        Link(body,"Continuar na Jornada adaptativa",()=>SelectJourney(h,h.Route,false));
        Link(body,"Ver progresso e conquistas",()=>JourneyPage("Progresso"));
    }

    private void FaithfulNotes(Panel body,JourneyHistory h)
    {
        foreach(var g in JourneyFaithful.Day(h,h.Date,snapshot).Where(FaithfulCatalog.IsNote))
        {
            if (g.Spoiler) Reveal(body,"route/"+g.Id,"observação do guia",g.Title+" · "+g.Details);
            else Note(body,"Guia · "+g.Title+" · "+g.Details,13);
        }
    }

    /// <summary>Divide o passado por possibilidade de retomada. Uma falta de leitura nunca
    /// cria uma dívida diária. As ações aqui não transferem a meta para Hoje.</summary>
    private void PastPanel(StackPanel body,JourneyHistory h)
    {
        var late=JourneyFaithful.Past(h,false);
        var review=JourneyFaithful.Past(h,true);
        if (late.Count==0 && review.Count==0)
        {
            if (journeyView=="Atrasos") Note(body,"Sem pendências anteriores neste roteiro.");
            return;
        }
        Link(body,(pendingExpanded ? "▾ " : "▸ ")+$"Pendências anteriores ({late.Count})"+
            (review.Count>0 ? $" · Conferir ({review.Count})" : ""),()=>
        {
            pendingExpanded=!pendingExpanded;
            if (pendingExpanded) { showUncertain=late.Count==0; backlogPage=0; }
            DrawJourney(true);
        });
        if (!pendingExpanded) return;
        var groups=Row(body,2);
        void Show(bool uncertain) { showUncertain=uncertain; backlogPage=0; DrawJourney(true); }
        Link(groups,"Recuperáveis",()=>Show(false),!showUncertain);
        Link(groups,"Para conferir",()=>Show(true),showUncertain);
        var entries=showUncertain ? review : late;
        if (entries.Count==0) { Note(body,"Sem etapas nesta seção."); return; }
        const int size=4;
        int pages=(entries.Count+size-1)/size;
        backlogPage=Math.Clamp(backlogPage,0,pages-1);
        if(pages>1)
        {
            var controls=Row(body,3);
            Link(controls,"‹",()=>{backlogPage--; DrawJourney(true);}).IsEnabled=backlogPage>0;
            Note(controls,$"{backlogPage+1} / {pages}");
            Link(controls,"›",()=>{backlogPage++; DrawJourney(true);}).IsEnabled=backlogPage+1<pages;
        }
        long generation=journeyGeneration;
        foreach (var item in entries.Skip(backlogPage*size).Take(size))
        {
            var g=item.Goal;
            Note(body,JourneyFaithful.Title(g,h),16);
            Note(body,DateLabel(DayIndex(g.Year,g.Season,g.EndDay))+" · "+item.Reason,13);
            var choices=Row(body,3);
            Link(choices,"Ver guia",()=>OpenRouteDay(h.Route,DayIndex(g.Year,g.Season,g.StartDay)));
            if (h.Done.GetValueOrDefault(g.Id)?.Review==true)
            {
                Link(choices,"Revisar",()=>JourneyPage("Revisão"));
                continue;
            }
            Link(choices,"Concluir",()=>
            {
                if (!Current(h,generation) || h.IsDone(g.Id)) return;
                h.Toggle(g.Id,g.Spoiler ? "Etapa especial" : g.Title);
                Replan(true);
            });
            Link(choices,"Dispensar",()=>
            {
                if (!Current(h,generation) || h.IsDone(g.Id)) return;
                h.Skipped.Add(g.Id);
                Replan(true);
            });
        }
    }

    private void OpenRouteDay(string route,int date)
    {
        comparisonRoute=route;
        comparisonDay=date;
        JourneyPage("Roteiro");
    }

    /// <summary>Uma semana de consulta não cria previsões além do último dia do guia.
    /// O dia atual usa a mesma seleção de condições e as mesmas confirmações do checklist.</summary>
    private void FaithfulAgenda(StackPanel body,JourneyHistory h)
    {
        int end=JourneyRoutes.Days(h.Route);
        if (snapshot is null) { Note(body,"Aguardando uma leitura válida. Consulte a aba Roteiro."); return; }
        if (h.Date>=end) { FinalBalance(body,h); PastPanel(body,h); return; }
        int first=h.Date+agendaOffset;
        var row=Row(body,3);
        Link(row,"‹ Semana",()=>{agendaOffset-=7; DrawJourney();}).IsEnabled=agendaOffset>0;
        Link(row,"Hoje",()=>{agendaOffset=0; DrawJourney();});
        Link(row,"Semana ›",()=>{agendaOffset+=7; DrawJourney();}).IsEnabled=first+7<end;
        for(int d=first;d<Math.Min(end,first+7);d++)
        {
            int date=d;
            Link(body,DateLabel(d),()=>OpenRouteDay(h.Route,date));
            int shown=0;
            foreach(var g in JourneyFaithful.Day(h,d,snapshot))
            {
                string key=JourneyFaithful.Key(g,d);
                bool note=FaithfulCatalog.IsNote(g);
                if (!note && (h.Skipped.Contains(key) || d>h.Date && h.IsDone(key))) continue;
                string state=note ? "Guia · " : h.IsDone(key) ? "✓ " :
                    h.Done.GetValueOrDefault(key)?.Review==true ? "Revisar · " : "";
                Note(body,state+(WindowLabel(g.StartMinute,g.EndMinute)+" "+JourneyFaithful.Title(g,h)).Trim(),14);
                shown++;
            }
            if (shown==0) Note(body,"Sem instruções pendentes para esta data.",13);
        }
        if(first+7>=end) Note(body,"Fim do calendário · "+h.Route,15);
    }
}
