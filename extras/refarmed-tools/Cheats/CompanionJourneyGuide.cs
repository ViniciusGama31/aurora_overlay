using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Refarmed.Tools.Cheats.IntegratedWindow;
using static Refarmed.Tools.Cheats.JourneyBook;
using static Refarmed.Tools.Cheats.JourneyPlanner;
using static Refarmed.Tools.JourneyHistory;

namespace Refarmed.Tools.Cheats;

// Navegação da enciclopédia, agenda, roteiro original e progresso da Jornada, com controle local de spoilers.
internal sealed partial class Companion
{
    // Os índices são os códigos de reação de JourneyBook. Preserve a ordem do mais favorável ao menos favorável.
    private readonly string[] reactions=["Ama","Gosta","Neutro","Não gosta","Odeia"];
    private int agendaOffset;
    private int giftPage;
    private string eventFilter="";
    private int eventPage;
    private string activeEvent="";
    /// <summary>Mostra os nomes dos festivais e identifica outras cenas por pessoa e local para evitar spoilers.</summary>
    private static string EventLabel(JourneyEvent e) => e.Id.StartsWith("festival-") ? e.Title :
        (e.Person=="" ? "Evento" : e.Person)+" · "+e.Place;
    /// <summary>Aplica o formato de relógio configurado no port também aos compromissos do guia.</summary>
    private string JourneyTime(int minute)=>PanelCatalog.FormatTime((uint)minute,integratedClock24);
    /// <summary>Apresenta o intervalo de um compromisso no formato de relógio adotado pela partida.</summary>
    private string WindowLabel(int? start,int? end) =>
        (start is >=0 ? JourneyTime(start.Value) : "")+(end is >=0 ? (start is >=0 ? "–" : "Até ")+JourneyTime(end.Value) : "");
    /// <summary>Exibe as duas datas possíveis quando ainda falta confirmar o aniversário do jogador.</summary>
    private static string Birth(JourneyPerson person,JourneySnapshot? s)
    {
        int day=Birthday(person,s);
        if(person.Season<0) return "Data definida pela partida";
        return (day>0 ? day.ToString() : $"{person.Birthday} ou {person.Alternative} (a confirmar)")+" de "+SeasonName(person.Season);
    }
    /// <summary>Controla a visibilidade de uma informação sensível usando sua chave no histórico atual.</summary>
    private void Reveal(Panel body,string key,string title,string text)
    {
        if(string.IsNullOrWhiteSpace(text)) return;
        // Sem Jornada, as revelações duram apenas nesta sessão. Com histórico, cada trecho possui sua própria chave.
        var keys=journal?.Revealed??sessionReveals;
        bool show=keys.Contains(key) || journal?.Spoilers==true;
        if(journal?.Spoilers!=true)
            Link(body,(show ? "Ocultar " : "Revelar ")+title,()=>
            {
                if(!keys.Remove(key)) keys.Add(key);
                if (journal!=null) Replan(true); else DrawJourney(true);
            });
        else Note(body,title,16);
        if(show) Note(body,text);
    }

    /// <summary>Pesquisa pessoas e mostra os valores disponíveis junto aos nomes.</summary>
    private void PersonList(StackPanel body)
    {
        Link(body,"Buscar por presente",()=>JourneyPage("Itens"));
        var list=new StackPanel();
        void Filter(string q)
        {
            searchText=q;
            list.Children.Clear();
            // A busca do HUD conhece os nomes alternativos. Inclua também pessoas do guia sem cartão de localização.
            var ids=VillagerOverlay.Search(q).Select(p=>p.Name).ToHashSet();
            foreach(var p in People.Where(p=>ids.Contains(p.Name) || Matches(p.Name,q)).OrderBy(p=>p.Name))
            {
                string value=snapshot?.Affection.TryGetValue(p.Name,out int a)==true ? Score(a) : "—";
                Link(list,p.Name+" · "+value+(journal?.Peaks.ContainsKey(p.Name)==true ? " ★" : ""),()=>OpenPerson(p.Name));
            }
            if (list.Children.Count==0) Note(list,"Nenhum nome encontrado.");
        }
        AddVirtualKeyboard(body,Filter,searchText);
        body.Children.Add(list);
        Filter(searchText);
    }
    /// <summary>
    /// Reúne rotina, presentes, cenas, evolução e atalhos da pessoa selecionada sem alterar o jogo ao abrir.
    /// </summary>
    private void PersonDetails(StackPanel body)
    {
        var p=People.FirstOrDefault(x=>x.Name==selectedPerson);
        if(p==null) { Note(body,"Ficha indisponível."); return; }
        string name=p.Name;
        bool candidate=Candidates.Contains(name);
        var tabs=Row(body,3);
        foreach(var page in new[]{"Geral","Rotina","Presentes","Eventos","Progresso","Cheats"})
            Link(tabs,page,()=>{section=page;giftPage=0;DrawJourney();},page==section);
        var village=VillagerOverlay.People.FirstOrDefault(x=>x.Name==name);
        var position=locations.GetValueOrDefault(name);
        // Sem uma Jornada ativa a ficha ainda pode consultar a posição pela sessão do jogo.
        if (journal==null && game is {Alive:true} current && village!=null)
            RunIntegrated(()=>position=current.ReadVillager(village));
        int points=snapshot?.Affection.GetValueOrDefault(name,-1)??-1;
        if(section=="Geral")
        {
            var intro=new DockPanel();
            var initials=Label(name[..1],24,Brushes.White);
            initials.HorizontalAlignment=HorizontalAlignment.Center;
            intro.Children.Add(new Border {Background=Brushes.DarkOliveGreen,CornerRadius=new CornerRadius(22),
                Width=44,Height=44,Margin=new Thickness(4),Child=initials});
            Note(intro,name+" · "+Birth(p,snapshot)+"\n"+(points<0 ? "Vínculo indisponível" : Score(points)+(candidate ? " · Coração "+Heart(points) : " de amizade")),15);
            body.Children.Add(intro);
            Note(body,p.Bio);
            if (position!=null) Note(body,position.Tooltip);
            else Note(body,"Local atual não confirmado. Confira a rotina.");
            if (village!=null)
                Link(body,trackedVillagers.Contains(village) ? "Remover do rodapé" : "Acompanhar no rodapé",()=>{ToggleTrackedVillager(village); DrawJourney(true);});
            if (snapshot!=null)
            {
                if(GiftAtCap(name,snapshot)) Note(body,"Limite atingido. Com devolução ativa, um presente positivo sem ganho fica na sua mão.");
                if(snapshot.Facts.GetValueOrDefault("gifted:"+name)) Note(body,"Presente de hoje já registrado.");
                // Inclua apenas itens na mochila cujo estoque total permita presentear sem usar uma unidade reservada.
                var available=Gifts(name).Where(x=>x.Reaction<2 && snapshot.Bag.GetValueOrDefault(x.Id)>0 &&
                    snapshot.Bag.GetValueOrDefault(x.Id)+snapshot.Storage.GetValueOrDefault(x.Id)>(journal?.IngredientReservations.GetValueOrDefault(x.Id)??0)).ToList();
                Note(body,available.Count>0 ? "Com você · "+string.Join(", ",available.Select(x=>x.Name)) : "Confira as alternativas em Presentes.");
            }
            if (candidate && journal!=null && snapshot!=null) Note(body,Marriage(journal,snapshot));
            Note(body,"Fonte · "+p.Source,12);
        }
        if (section=="Rotina")
        {
            Note(body,position?.Tooltip??"Sem leitura de localização individual.");
            Note(body,"Referência habitual",18);
            Note(body,p.Routine);
            if(village!=null && snapshot is { } today)
            {
                Note(body,"Previsão de hoje · por horário",16);
                string? last=null;
                // Percorra o dia agrícola das 6h até a manhã seguinte. A rotina recebe o horário civil
                // e a lista exibe somente mudanças de destino, sem repetir o mesmo lugar a cada dez minutos.
                for(int minute=360;minute<1800;minute+=10)
                {
                    string? place=VillagerOverlay.Track(village.Id,today.Weekday,minute%1440,today.Season,today.Weather,
                        VillagerOverlay.Festival(today.Season,today.Day));
                    if(place!=null && place!=last) Note(body,JourneyTime(minute%1440)+" · "+place,13);
                    last=place;
                }
            }
            Note(body,"Chuva, eventos e festivais podem mudar a rotina. Local atribuído não garante presença.");
            Note(body,p.Source,12);
        }
        if(section=="Presentes")
        {
            var options=Gifts(name).OrderBy(g=>g.Reaction).ThenByDescending(g=>snapshot?.Bag.GetValueOrDefault(g.Id)>0).ThenBy(g=>g.Name).ToArray();
            Note(body,"Selecione um item para consultar as fontes e a obtenção. Itens sem reação verificada ficam fora da lista.");
            int pages=Math.Max(1,(options.Length+9)/10);
            giftPage=Math.Clamp(giftPage,0,pages-1);
            var controls=Row(body,3);
            Link(controls,"‹",()=>{giftPage--; DrawJourney();}).IsEnabled=giftPage>0;
            Note(controls,$"{giftPage+1} / {pages}");
            Link(controls,"›",()=>{giftPage++; DrawJourney();}).IsEnabled=giftPage+1<pages;
            foreach (var g in options.Skip(giftPage*10).Take(10))
            {
                int amount=snapshot?.Bag.GetValueOrDefault(g.Id)??0;
                Link(body,$"{reactions[g.Reaction]} · {g.Name}"+(amount>0 ? " ×"+amount : ""),()=>ShowGift(name,g));
            }
            Note(body,GiftSource,12);
        }
        if(section=="Eventos")
        {
            var relevant=Events.Where(e=>e.Person==name).ToList();
            foreach(var e in relevant) Link(body,EventLabel(e),()=>OpenEvent(e.Id));
            if(relevant.Count==0) Note(body,"Nenhuma cena individual catalogada. Confira os eventos gerais.");
            Link(body,"Todos os eventos",()=>JourneyPage("Eventos"));
        }
        if(section=="Progresso")
        {
            if (points>=0) Meter(body,Score(points)+(candidate ? " · "+Heart(points) : " de amizade"),points,candidate?65535:255);
            if (points>=0 && points<(candidate ? 65535 : 255))
            {
                int target=candidate ? NextHeart(points) : 255;
                Note(body,$"{(target is 255 or 65535 ? "Máximo" : "Coração "+Heart(target))} · faltam {Score(target-points)} pontos.");
            }
            if(snapshot?.Options.HardMode==true && village!=null)
                Note(body,"Difícil · os ganhos positivos de amizade e romance caem pela metade. O jogo acumula as frações.");
            if(snapshot?.Options.GiftBack==true)
                Note(body,"A devolução protege entregas sem ganho. Presentes negativos ainda podem reduzir os pontos.");
            if(snapshot is { } sprite && Catalog.SpriteNames.Contains(name))
            {
                var values=sprite.Values;
                if(values.TryGetValue("harvestSkill:"+name,out int skill))
                    Note(body,$"Habilidades de 0 a 255 · colheita {skill} · rega {values["waterSkill:"+name]} · animais {values["animalSkill:"+name]}");
                if(values.TryGetValue("contractDays:"+name,out int days) && values.TryGetValue("job:"+name,out int job))
                {
                    // O contrato é uma máscara de tarefas. Um duende pode ter mais de uma atividade atribuída.
                    var tasks=new List<string>();
                    if((job&1)!=0) tasks.Add("colher");
                    if((job&2)!=0) tasks.Add("regar");
                    if((job&4)!=0) tasks.Add("cuidar dos animais");
                    Note(body,$"Contrato · {days} dia(s) · "+string.Join(", ",tasks));
                }
                if(sprite.Options.SpriteHire && sprite.Options.PriceKnown)
                    Note(body,$"Por duende com o Chef · semana {Score(sprite.Options.SpriteWeekCost)} G · 30 dias {Score(sprite.Options.SpriteMonthCost)} G");
            }
            if(journal is { } h)
            {
                if (h.Best.TryGetValue(name,out int best)) Note(body,"Maior valor observado · "+Score(best));
                if (h.Peaks.TryGetValue(name,out var mark)) Note(body,"★ 65.535 em "+DateLabel(mark.Date)+" · "+JourneyTime(mark.Minute));
                if (snapshot!=null)
                {
                    foreach(var (type,label) in new[]{("talk","Conversa"),("gift","Presente")})
                    {
                        string id=DayKey(h,type+"/"+name);
                        bool observed=h.AutoGoals.Contains(id) && h.IsDone(id);
                        Link(body,(h.IsDone(id)?"✓ ":"○ ")+label+" de hoje"+(observed ? " · Jogo" : ""),
                            ()=>{h.Toggle(id,label+" · "+name);Replan(true);},h.IsDone(id)).IsEnabled=!observed;
                        // Exclua da contagem as confirmações que ainda aguardam revisão após uma restauração.
                        var history=h.Done.Where(d=>d.Key.EndsWith("/"+type+"/"+name) && !d.Value.Review).Select(d=>d.Value).OrderByDescending(m=>m.Date).ToList();
                        if (history.Count!=0) Note(body,$"{history.Count} registros · último em {DateLabel(history[0].Date)}");
                    }
                    Note(body,"O Aurora lê os sinais diários dos moradores. Confirme manualmente se a ação não aparecer.");
                }
            }
            else Link(body,"Escolher Jornada",()=>JourneyPage("Jornadas"));
        }
        if(section=="Cheats")
        {
            Note(body,"Abrir um editor não altera a partida. Confira os valores antes de aplicar.");
            foreach (var entry in PanelCatalog.Entries.Where(e=>Matches(e.Name,name) || e.Name=="Item na mochila 1"))
                Link(body,entry.Name,()=>OpenIntegratedCheat(entry,"Voltar à Jornada"));
            Link(body,"Ver todos os cheats",()=>OpenIntegratedTab("Cheats"));
        }
        Link(body,"‹ Todos os personagens",()=>JourneyPage("Pessoas"));
    }

    /// <summary>
    /// Apresenta sete dias da agenda adaptada, incluindo aniversários, previsões publicadas e metas do
    /// jogador.
    /// </summary>
    private void Agenda(StackPanel body)
    {
        int today=journal?.Date??-1;
        if (today<0) { Note(body,"Escolha uma Jornada para consultar a semana."); Link(body,"Ver eventos",()=>JourneyPage("Eventos")); return; }
        if (journal is { Faithful:true } faithful) { FaithfulAgenda(body,faithful); return; }
        var row=Row(body,3);
        Link(row,"‹ Semana",()=>{agendaOffset-=7; DrawJourney();}).IsEnabled=agendaOffset>0;
        Link(row,"Hoje",()=>{agendaOffset=0; DrawJourney();});
        Link(row,"Semana ›",()=>{agendaOffset+=7;DrawJourney();});
        // Todas as datas da semana usam a mesma distribuição de metas, incluindo as tarefas remarcadas.
        var schedulePlan=JourneyReschedule.Schedule(journal!,snapshot);
        Link(body,"Ver pendências",()=>JourneyPage("Atrasos"));
        for(int d=today+agendaOffset;d<today+agendaOffset+7;d++)
        {
            int year=d/120+1, season=d/30%4, day=d%30+1;
            Note(body,DateLabel(d),18);
            foreach(var p in People.Where(p=>p.Season==season))
            {
                if(Birthday(p,snapshot)==day) Link(body,"Aniversário · "+p.Name,()=>OpenPerson(p.Name));
                if(Birthday(p,snapshot)<0 && (p.Alternative==day || p.Birthday==day))
                    Note(body,p.Name+" · confirmar aniversário de acordo com a data do jogador.");
            }
            var schedule=new List<(int Minute,string Text,Action? Open)>();
            foreach(var e in Events.Where(e=>e.Scheduled && Occurs(e,year,season,day)))
                schedule.Add((Clock(e.StartMinute),WindowLabel(e.StartMinute,e.EndMinute)+" "+EventLabel(e),()=>OpenEvent(e.Id)));
            if (journal!=null)
            {
                foreach (var g in schedulePlan.ForDay(d).Where(g=>!g.Id.StartsWith("routine-")))
                {
                    string state=journal.IsDone(g.Id) ? "✓ " : JourneyReschedule.Delayed(d,g) ? "Retomar · " : "";
                    schedule.Add((Clock(g.StartMinute??-1),state+WindowLabel(g.StartMinute,g.EndMinute)+" "+(g.Spoiler ? "Etapa especial" : g.Title),null));
                }
                foreach(var p in journal.Personal.Where(p=>p.Date==d || p.Repeat && p.Date<=d)) Note(body,"Meta · "+p.Label);
                foreach(var goal in AgriculturePlanner.Goals(journal.Id,journal.FarmToken,d))
                    Note(body,goal.Label);
            }
            foreach(var item in schedule.OrderBy(x=>x.Minute))
                if(item.Open==null) Note(body,item.Text.Trim()); else Link(body,item.Text.Trim(),item.Open);
        }
    }

    /// <summary>Preserva o identificador da cena durante a navegação entre a lista, a agenda e a ficha.</summary>
    private void OpenEvent(string id)
    {
        activeEvent=id;
        JourneyPage("Evento");
    }
    /// <summary>
    /// Filtra a lista de cenas e permite alterar o nível de exposição de spoilers apenas na Jornada atual.
    /// </summary>
    private void EventList(StackPanel body)
    {
        if(journal is { } h)
        {
            Link(body,h.Spoilers ? "Restaurar revelação progressiva" : "Mostrar todos os spoilers desta Jornada",()=>
            {
                h.Spoilers=!h.Spoilers;
                // Restaurar a revelação progressiva oculta também os trechos já abertos individualmente.
                if(!h.Spoilers) h.Revealed.Clear();
                Replan(true);
            });
        }
        var filters=Row(body,3);
        foreach(var f in new[]{"Todos","Festivais","Pessoais","Frutas","Pendentes","Revistos"})
            Link(filters,f,()=>{eventFilter=f;eventPage=0;DrawJourney();},f==eventFilter);
        var events=Events.Where(e=>eventFilter switch {
            "Festivais"=>e.Id.StartsWith("festival-"),"Pessoais"=>e.Person!="","Frutas"=>e.Id.StartsWith("berry-"),
            "Pendentes"=>journal is { } j && !j.IsDone(e.Id) && !j.Skipped.Contains(e.Id) && (snapshot==null || !ReviewEvent(e,snapshot)),
            "Revistos"=>journal is { } r && (r.IsDone(e.Id) || r.Skipped.Contains(e.Id)),_=>true }).ToArray();
        if(events.Length==0) { Note(body,"Sem eventos neste filtro."); return; }
        eventPage=Math.Clamp(eventPage,0,(events.Length-1)/12);
        var row=Row(body,3);
        Link(row,"‹",()=>{eventPage--; DrawJourney();}).IsEnabled=eventPage>0;
        Note(row,$"{eventPage+1}/{(events.Length+11)/12}");
        Link(row,"›",()=>{eventPage++; DrawJourney();}).IsEnabled=(eventPage+1)*12<events.Length;
        foreach(var e in events.Skip(eventPage*12).Take(12))
            Link(body,(journal?.IsDone(e.Id)==true ? "✓ " : "")+EventLabel(e),()=>OpenEvent(e.Id));
    }
    /// <summary>
    /// Separa as decisões de confirmar presença, reabrir uma cena e excluir um ramo incompatível.
    /// </summary>
    private void EventDetails(StackPanel body)
    {
        var e=Events.First(x=>x.Id==activeEvent);
        Link(body,"‹ Eventos",()=>JourneyPage("Eventos"));
        Note(body,EventLabel(e),18);
        Note(body,(e.Year>0 ? "Ano "+e.Year+" · " : "")+SeasonName(e.Season)+(e.Day>0 ? " · "+e.Day+(e.EndDay>e.Day ? "–"+e.EndDay : "") : "")+
            " "+WindowLabel(e.StartMinute,e.EndMinute));
        Note(body,e.Place+" · "+e.Requirements);
        if(snapshot!=null && ReviewEvent(e,snapshot))
            Note(body,"O compromisso atual pode impedir este ramo. Confira o histórico.");
        Reveal(body,e.Id+"/story","história",e.Title+" · "+e.Story);
        Reveal(body,e.Id+"/answers","respostas",e.Answers);
        Reveal(body,e.Id+"/outcome","consequências",e.Consequences);
        if(journal is { } h && snapshot!=null)
        {
            // Espelhe a participação no checklist diário apenas se a cena estiver prevista para a data atual.
            string daily=DayKey(h,e.Id);
            bool due=e.Scheduled && Occurs(e,snapshot.Year,snapshot.Season,snapshot.Day);
            Link(body,h.IsDone(e.Id) ? "Reabrir evento" : "Confirmar que participei",()=>
            {
                h.Toggle(e.Id,EventLabel(e));
                if(due) { if(h.IsDone(e.Id)) h.Done[daily]=h.Done[e.Id]; else h.Done.Remove(daily); }
                h.Skipped.Remove(e.Id); Replan(true);
            });
            if(!h.IsDone(e.Id)) Link(body,h.Skipped.Contains(e.Id) ? "Incluir novamente" : "Ramo incompatível ou passado incerto",()=>
            {
                if(!h.Skipped.Remove(e.Id)) h.Skipped.Add(e.Id);
                Replan(true);
            });
        }
        if (People.Any(p=>p.Name==e.Person)) Link(body,"Ficha de "+e.Person,()=>OpenPerson(e.Person));
        Note(body,"A página externa pode revelar spoilers · "+e.Source,12);
    }

    /// <summary>
    /// Mostra a instrução original e habilita ações de revisão apenas quando pertencem ao roteiro ativo.
    /// </summary>
    private void RouteCard(Panel body,RouteGoal g,string route,bool editable=true)
    {
        Note(body,(g.Spoiler ? "Etapa especial" : g.Title)+" · "+WindowLabel(g.StartMinute,g.EndMinute),16);
        Note(body,g.StartDay==g.EndDay ? $"Dia {g.StartDay}" : $"Dias {g.StartDay} a {g.EndDay}",12);
        if(g.Spoiler) Reveal(body,"route/"+g.Id,"etapa original",g.Title+" · "+g.Details);
        else Note(body,g.Details);
        if (!editable || journal is not { } h || snapshot is null || h.Route!=route) return;
        if (h.Faithful)
        {
            Note(body,FaithfulCatalog.SourceNote(g),12);
            if(FaithfulCatalog.IsNote(g)) return;
        }
        int date=DayIndex(g.Year,g.Season,g.StartDay);
        if (date>h.Date) return;
        string key=h.Faithful ? JourneyFaithful.Key(g,date) : g.Id;
        if (JourneyFaithful.CheckPart(h,key))
            Note(body,"Esta parte precisa de confirmação própria. A marca do resumo foi preservada.",13);
        if(h.Done.GetValueOrDefault(key)?.Review==true)
        {
            Link(body,"Revisar após carregar",()=>JourneyPage("Revisão"));
            return;
        }
        if(h.AutoGoals.Contains(key) && h.IsDone(key) && h.Done.TryGetValue(key,out var mark))
        {
            Note(body,$"Confirmado pelo jogo · {DateLabel(mark.Date)} às {JourneyTime(mark.Minute)}");
            return;
        }
        // A consulta de outro dia não pode registrar uma ocorrência diária como se fosse de hoje.
        if (h.Faithful && FaithfulCatalog.IsRoutine(g) && date!=h.Date) return;
        long generation=journeyGeneration;
        Link(body,h.IsDone(key) ? "Reabrir etapa" : "Confirmar etapa",()=>
        {
            if(!Current(h,generation)) return;
            h.Skipped.Remove(key);
            h.Toggle(key,g.Spoiler ? "Etapa especial" : g.Title);
            Replan(true);
        });
        if(!h.IsDone(key) && JourneyReschedule.Delayed(h,g))
            Link(body,h.Skipped.Contains(key) ? "Voltar a planejar" : "Dispensar esta etapa",()=>
            {
                if(!Current(h,generation)) return;
                if(!h.Skipped.Remove(key)) h.Skipped.Add(key);
                Replan(true);
            });
    }
    /// <summary>
    /// Compartilha os controles de dia e nível entre a comparação da Jornada e a consulta offline.
    /// </summary>
    private static void RouteControls(StackPanel body,string route,int date,Action<string,int> change)
    {
        var row=Row(body,2);
        // Ao alternar o nível consultado, ajuste o dia se o novo roteiro terminar antes da data em exibição.
        foreach(var name in JourneyRoutes.Names)
            Link(row,name,()=>change(name,Math.Min(date,JourneyRoutes.Days(name)-1)),route==name);
        Note(body,DateLabel(date),18);
        var dates=Row(body,4);
        foreach(int delta in new[]{-30,-1,1,30})
            Link(dates,delta>0 ? "+"+delta : delta.ToString(),()=>change(route,date+delta)).IsEnabled=date+delta>=0 && date+delta<JourneyRoutes.Days(route);
    }
    /// <summary>
    /// Exibe o roteiro de referência sem trocar o nível do histórico que está sendo acompanhado.
    /// </summary>
    private void Compare(StackPanel body)
    {
        Note(body,(journal?.Faithful==true ? "Detonado fiel" : "Referência adaptativa")+" · A consulta não troca sua Jornada.");
        RouteControls(body,comparisonRoute,comparisonDay,(r,d)=>{comparisonDay=d;comparisonRoute=r;DrawJourney();});
        if(journal is {Date:>=0} h) Link(body,"Voltar à data da partida",()=>
        {comparisonRoute=h.Route;comparisonDay=Math.Min(h.Date,JourneyRoutes.Days(h.Route)-1);DrawJourney();});
        bool faithful=journal?.Faithful==true;
        var list=faithful ? FaithfulCatalog.ForDay(comparisonRoute,comparisonDay/120+1,comparisonDay/30%4,comparisonDay%30+1) :
            JourneyRoutes.ForDay(comparisonRoute,comparisonDay/120+1,comparisonDay/30%4,comparisonDay%30+1);
        if(list.Count==0) Note(body,"Dia sem instruções no detonado.");
        else if(!faithful && list.All(g=>g.Id.StartsWith("routine-"))) Note(body,"Sem metas específicas nesta data. Veja as sugestões do Aurora em Hoje.");
        foreach(var g in list) RouteCard(body,g,comparisonRoute);
        Note(body,"Fonte externa com possíveis spoilers · "+JourneyRoutes.Source(comparisonRoute),12);
    }
    /// <summary>
    /// Mostra separadamente a nota estimada da fazenda, a execução do roteiro e objetivos complementares.
    /// </summary>
    private void ProgressView(StackPanel body,JourneyHistory h)
    {
        var s=snapshot;
        if(s?.FarmScore is int score) Meter(body,$"Fazenda · estimativa {score}%",score,100);
        else Note(body,"Fazenda · nota indisponível");
        // O progresso do roteiro exclui as tarefas de rotina que se repetem diariamente.
        var all=h.Faithful ? JourneyFaithful.Objectives(h.Route).ToArray() :
            JourneyRoutes.All(h.Route).Where(g=>!g.Id.StartsWith("routine-")).ToArray();
        int done=all.Count(g=>h.IsDone(g.Id));
        Meter(body,$"{h.Route} · {done}/{all.Length} objetivos",done,all.Length);
        // Cada pessoa conta uma vez, mesmo que tenha recebido presentes em vários dias.
        int interactions=People.Count(p=>p.Name!="Bebê" && h.Done.Any(d=>d.Key.EndsWith("/gift/"+p.Name) && !d.Value.Review));
        Meter(body,$"Extras · {h.Peaks.Count}/5 recordes · presentes para {interactions}/39",interactions+h.Peaks.Count,44);
        Note(body,$"Coleções · {Events.Count(e=>e.Id.StartsWith("berry-") && h.IsDone(e.Id))}/11 fontes de frutas registradas · {Events.Count(e=>h.IsDone(e.Id))} eventos confirmados.");
        Link(body,"Ver fontes das frutas",()=>{eventFilter="Frutas";eventPage=0;JourneyPage("Eventos");});
        Note(body,"A nota da fazenda é independente dos objetivos e das coleções.");
        if(s!=null)
        {
            Note(body,$"Receitas · {s.Recipes?.ToString()??"—"}   Power Berries · {s.Berries?.ToString()??"—"}/10");
            Note(body,"Mystic Berry · "+(s.MysticBerry switch {true=>"obtida",false=>"pendente",_=>"desconhecida"}));
            Note(body,Marriage(h,s),16);
        }
        foreach(string name in Candidates)
            Link(body,name+" · "+(h.Peaks.ContainsKey(name)?"★ 65.535": "máximo ainda não observado"),()=>OpenPerson(name));
        Link(body,"Revisar eventos",()=>JourneyPage("Eventos"));
        Link(body,"Mudar de Jornada",()=>JourneyPage("Jornadas"));
    }
    /// <summary>
    /// Abre uma consulta independente ao calendário editorial, disponível mesmo sem processo de jogo.
    /// </summary>
    private void OpenOfflineJourney()
    {
        var panel=new StackPanel {Margin=new Thickness(18)};
        var scroll=new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var offline=new Window {Title="Aurora · Roteiros offline",Width=510,Height=Math.Min(680,SystemParameters.WorkArea.Height),
            Owner=this,Content=scroll,Background=new SolidColorBrush(Color.FromRgb(61,41,27)),WindowStartupLocation=WindowStartupLocation.CenterOwner};
        void ShowDay(string r,int date)
        {
            panel.Children.Clear();scroll.ScrollToTop();
            Note(panel,"Jornada · detonado fiel",23);
            Note(panel,"Consulta offline · As marcações da partida permanecem intactas.",13);
            RouteControls(panel,r,date,ShowDay);
            var list=FaithfulCatalog.ForDay(r,date/120+1,date/30%4,date%30+1);
            if(list.Count==0) Note(panel,"Dia sem instruções no detonado.");
            foreach(var g in list)
            {
                Note(panel,FaithfulCatalog.SourceNote(g),12);
                // A consulta offline guarda a revelação no próprio controle. Mudar de página volta a ocultar o conteúdo.
                if(g.Spoiler)
                {
                    var text=Label(g.Title+" · "+g.Details);
                    text.Visibility=Visibility.Collapsed;
                    Link(panel,"Alternar conteúdo da etapa especial",()=>text.Visibility=text.IsVisible ? Visibility.Collapsed : Visibility.Visible);
                    panel.Children.Add(text);
                }
                else Note(panel,g.Title+" "+WindowLabel(g.StartMinute,g.EndMinute)+"\n"+g.Details);
            }
            Note(panel,"Fonte externa com possíveis spoilers · "+JourneyRoutes.Source(r),12);
        }
        ShowDay("Normal",1);
        offline.Show();
    }
}
