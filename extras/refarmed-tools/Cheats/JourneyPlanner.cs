using static Refarmed.Tools.Cheats.JourneyBook;
using static Refarmed.Tools.JourneyHistory;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Tarefa pronta para exibição, com origem, prioridade, prazo e chave de confirmação no histórico.
/// </summary>
internal sealed record DailyTask(string Key, string Title, string Reason, int Priority,
    int Start = -1, int End = -1, string? Person = null, string? Event = null,
    bool Automatic = false, bool Later = false, RouteGoal? Goal = null, bool Routine = false);

/// <summary>Destinação de uma unidade de produto a uma pessoa e ao local previsto da visita.</summary>
internal sealed record GiftPlan(string Person, JourneyGift Gift, string From, string Place);
/// <summary>
/// Saldo de um produto após reservar ingredientes e presentes. A receita calculada considera apenas o
/// excedente.
/// </summary>
internal sealed record StockEstimate(int Item,int Count,int Reserve,int Gifts,int Price)
{
    /// <summary>Unidades livres para venda após descontar as reservas e os presentes já alocados.</summary>
    internal int Surplus=>Math.Max(0, Count - Reserve - Gifts);
    /// <summary>Unidades ainda necessárias para completar a reserva de ingredientes.</summary>
    internal int Missing=>Math.Max(0, Reserve-Count);
    /// <summary>Receita projetada em G. O cálculo usa 64 bits antes da multiplicação.</summary>
    internal long Proceeds=>(long)Price*Surplus;
}
/// <summary>Tarefas e entregas calculadas com base na mesma amostra da partida.</summary>
internal sealed record DailyPlan(List<DailyTask> Tasks,List<GiftPlan> Gifts)
{
    /// <summary>
    /// Seleciona a primeira tarefa acionável que não esteja concluída, adiada, em revisão ou dispensada.
    /// </summary>
    internal DailyTask? Next(JourneyHistory h) => Tasks.FirstOrDefault(t=>!t.Automatic && !t.Later &&
        !h.IsDone(t.Key) && h.Done.GetValueOrDefault(t.Key)?.Review != true && !h.Skipped.Contains(t.Key));
}

/// <summary>
/// Concilia roteiro, cuidados, eventos e amizades para sugerir o próximo passo sem enviar ações ao jogo.
/// </summary>
internal static class JourneyPlanner
{
    /// <summary>
    /// Converte pontuação em faixa de cor. O vermelho começa antes do máximo registrado na Jornada.
    /// </summary>
    internal static string Heart(int value) => value switch
    {
        <0 => "Desconhecido", <5000 => "Preto", <20000 => "Roxo", <30000 => "Azul",
        <40000 => "Verde", <50000 => "Amarelo", <60000 => "Laranja", _ => "Vermelho"
    };
    /// <summary>
    /// Resolve a data alternativa apenas quando há informações suficientes para detectar a coincidência.
    /// </summary>
    internal static int Birthday(JourneyPerson p,JourneySnapshot? s)
    {
        if (p.Alternative<1) return p.Birthday;
        if (s is null || s.PlayerBirthdayDay < 1 || s.PlayerBirthdaySeason < 0) return -1;
        return s.PlayerBirthdayDay==p.Birthday && s.PlayerBirthdaySeason==p.Season ? p.Alternative : p.Birthday;
    }
    /// <summary>
    /// Avalia a condição declarada no roteiro. Sem evidência suficiente, a etapa fica para confirmação.
    /// </summary>
    internal static bool Satisfied(RouteGoal g,JourneySnapshot? s)
    {
        if (s is null || g.Condition is not string condition) return false;
        // O roteiro aceita uma chave de evidência, item:ID ou a comparação de uma métrica com um mínimo.
        var parts=condition.Split(">=");
        if (parts.Length==1)
        {
            if (condition.StartsWith("item:") && int.TryParse(condition[5..],out int id))
                return s.Bag.GetValueOrDefault(id)>0 || s.Storage.GetValueOrDefault(id)>0;
            return s.Facts.GetValueOrDefault(condition) || s.Values.GetValueOrDefault(condition)>0 ||
                condition=="mystic" && s.MysticBerry==true;
        }
        if (parts.Length!=2 || !int.TryParse(parts[1],out int target)) return false;
        int? amount=parts[0] switch
        {
            "money"=>s.Money, "berries"=>s.Berries, "recipes"=>s.Recipes,
            // O roteiro mede melhorias da mochila. A amostra informa a quantidade de espaços.
            "bag"=>s.Capacity switch {8=>2,4=>1,2=>0,_=>-1},
            "mystic"=>s.MysticBerry==true ? 1 : 0,
            _=>s.Values.GetValueOrDefault(parts[0],-1)
        };
        return amount>=target;
    }

    /// <summary>Cria uma chave diária que permite repetir a tarefa sem sobrescrever dias anteriores.</summary>
    internal static string DayKey(JourneyHistory h,string key) => $"{h.Date}/{key}";
    /// <summary>
    /// Verifica a janela de calendário da oportunidade, independentemente da participação do jogador.
    /// </summary>
    internal static bool Occurs(JourneyEvent e,int year,int season,int day) =>
        (e.Id!="festival-0-01" || year>1) && (e.Year<0 || e.Year==year) && (e.Season<0 || e.Season==season) &&
        (e.Day<=0 || day>=e.Day && day<=Math.Max(e.Day,e.EndDay));
    /// <summary>Considera noivado e casamento confirmados ao decidir se ainda cabe sugerir um
    /// pedido.</summary>
    internal static bool Committed(JourneySnapshot s) => s.Married==true || s.Engaged==true;
    /// <summary>Sinaliza as cenas de pretendentes que exigem revisão após compromisso próprio ou
    /// casamento rival.</summary>
    internal static bool ReviewEvent(JourneyEvent e,JourneySnapshot s) =>
        Candidates.Contains(e.Person) && (Committed(s) || s.Facts.GetValueOrDefault("rivalMarried:"+e.Person));
    /// <summary>
    /// Recomenda revisar recordes e eventos antes do pedido, preservando a decisão de casamento do jogador.
    /// </summary>
    internal static string Marriage(JourneyHistory h, JourneySnapshot s)
    {
        if (Committed(s)) return "Compromisso já assumido. Confira o histórico de eventos manualmente.";
        if (s.Engaged is null || s.Married is null) return "Confirme seu estado civil antes de prosseguir.";
        if (Candidates.Any(name=>s.Facts.GetValueOrDefault("rivalMarried:"+name)))
            return "Há um ramo rival confirmado. Revise as possibilidades antes de decidir.";
        int missing=Candidates.Count(name=>!h.Peaks.ContainsKey(name));
        if (missing>0) return $"Adie o pedido. Ainda faltam {missing} recordes de 65.535.";
        if (Events.Any(e=>Candidates.Contains(e.Person) && !e.Scheduled && !h.IsDone(e.Id) && !h.Skipped.Contains(e.Id)))
            return "Os cinco recordes estão completos. Revise eventos em aberto antes do pedido.";
        return "Você decide com quem casar. Confira o coração atual, a casa ampliada, os eventos e a pena azul.";
    }

    /// <summary>Identifica o limite de afeição usado pelo port ao devolver presentes sem ganho.</summary>
    internal static bool GiftAtCap(string name,JourneySnapshot s) => s.Options.GiftBack &&
        s.Affection.GetValueOrDefault(name,-1)>=(Candidates.Contains(name) ? 65535 : 255);

    /// <summary>Explica por que um presente pode render menos, voltar à mochila ou reduzir a pontuação.</summary>
    internal static string GiftNotice(string name,int reaction,JourneySnapshot s)
    {
        if(reaction is 3 or 4)
            return "Pode reduzir os pontos. Mesmo com devolução ativa, um presente negativo pode ser aceito.";
        if(GiftAtCap(name,s))
            return "Limite atingido. Se não houver ganho, o presente fica com você.";
        if(s.Facts.GetValueOrDefault("gifted:"+name))
            return s.Options.GiftBack ? "Já recebeu hoje. Se a repetição não render pontos, o presente ficará com você." :
                "Já recebeu hoje. Uma segunda entrega pode render menos pontos.";
        if(People.FirstOrDefault(p=>p.Name==name) is { } person && person.Season==s.Season && Birthday(person,s)==s.Day)
            return "Aniversário hoje. Priorize o primeiro presente de que a pessoa gosta.";
        return "";
    }

    /// <summary>
    /// Retorna o próximo limiar de cor ou o objetivo de 65.535 pontos para quem já atingiu o vermelho.
    /// </summary>
    internal static int NextHeart(int score) => score switch
    {
        <5000=>5000, <20000=>20000, <30000=>30000, <40000=>40000, <50000=>50000, <60000=>60000, _=>65535
    };

    /// <summary>
    /// Deduz apenas as unidades de presentes realmente alocadas ao estoque em mãos ou armazenado.
    /// </summary>
    internal static IEnumerable<StockEstimate> Estimate(JourneySnapshot s, JourneyHistory history, DailyPlan plan)
    {
        var gifts=plan.Gifts.Where(g=>g.From is "Com você" or "Armazenado").CountBy(g=>g.Gift.Id).ToDictionary();
        // Inclua também ingredientes sem estoque para que a interface possa indicar o que falta.
        foreach(int id in s.Bag.Keys.Union(s.Storage.Keys).Union(history.IngredientReservations.Keys))
            yield return new(id,s.Bag.GetValueOrDefault(id)+s.Storage.GetValueOrDefault(id),
                history.IngredientReservations.GetValueOrDefault(id),gifts.GetValueOrDefault(id),
                s.Options.PriceKnown ? s.Values.GetValueOrDefault("sale:"+id) : 0);
    }

    /// <summary>
    /// Deduz as reservas antes de distribuir produtos em cópias do estoque, evitando prometer a mesma unidade
    /// duas vezes.
    /// </summary>
    internal static List<GiftPlan> Allocate(IEnumerable<string> names,JourneySnapshot s,
        IReadOnlyDictionary<string,GameSession.VillagerReading> places, IReadOnlyDictionary<int,int>? reserved=null)
    {
        var bag=new Dictionary<int,int>(s.Bag);
        var storage=new Dictionary<int,int>(s.Storage);
        // Reserva-se primeiro o que já está guardado, deixando itens da mochila disponíveis para visitas.
        if(reserved!=null)
            foreach(var (id,count) in reserved)
            {
                int stored=Math.Min(count,storage.GetValueOrDefault(id));
                storage[id]=storage.GetValueOrDefault(id)-stored;
                bag[id]=Math.Max(0,bag.GetValueOrDefault(id)-(count-stored));
            }
        var plan=new List<GiftPlan>();
        foreach (var name in names.Distinct())
        {
            if(GiftAtCap(name,s) || s.Facts.GetValueOrDefault("gifted:"+name)) continue;
            // A sugestão exclui o ovo do evento de Popuri (0x125) e só aceita reações positivas.
            var options=Gifts(name).Where(g=>g.Id>0 && g.Id!=0x125 && g.Reaction is 0 or 1).OrderBy(g=>g.Reaction).ThenBy(g=>g.Id).ToList();
            // Prefira entregar o que já está na mochila, mesmo que haja outro presente melhor no depósito.
            var gift=options.FirstOrDefault(x=>bag.GetValueOrDefault(x.Id)>0);
            string from;
            if (gift!=null) { bag[gift.Id]--; from="Com você"; }
            else if ((gift=options.FirstOrDefault(x=>storage.GetValueOrDefault(x.Id)>0))!=null)
            { storage[gift.Id]--; from="Armazenado"; }
            else
            {
                gift=options.FirstOrDefault();
                if (gift==null) continue;
                from=s.InventoryComplete ? "Obter" : "Conferir estoque";
            }
            plan.Add(new(name,gift,from,places.GetValueOrDefault(name)?.Place ?? "A confirmar"));
        }
        return plan;
    }

    /// <summary>Reconhece metas de compra que dependem da abertura do supermercado.</summary>
    static bool Market(RouteGoal g) => g.Condition?.StartsWith("bag>=")==true ||
        g.Condition is "basket" or "basket>=1" || g.Title.Contains("supermercado",StringComparison.OrdinalIgnoreCase);
    /// <summary>
    /// Busca a próxima data possível para visitar o supermercado considerando horário, folgas e calendário.
    /// </summary>
    static string NextMarket(JourneySnapshot s)
    {
        for (int i=0;i<=7;i++)
        {
            int d=DayIndex(s.Year,s.Season,s.Day)+i;
            if ((s.Weekday+i)%7 is 0 or 2 || i==0 && Clock(s.Minute)>=1080 ||
                Events.Any(e=>e.Id.StartsWith("festival-") && Occurs(e,d/120+1,d/30%4,d%30+1))) continue;
            return (i==0 ? "hoje" : $"{d%30+1} de {SeasonName(d/30%4)}")+" às "+PanelCatalog.FormatTime(480,s.Options.Clock24);
        }
        return "consultar próxima abertura";
    }

    /// <summary>
    /// Monta e ordena o dia combinando evidências da rotina, previsões agrícolas e oportunidades do roteiro.
    /// </summary>
    internal static DailyPlan Build(JourneyHistory h,JourneySnapshot s,
        IReadOnlyDictionary<string,GameSession.VillagerReading> places)
    {
        string Key(string name)=>DayKey(h,name);
        // A rodada de presentes continua disponível como ferramenta independente nos dois modos.
        var roster=People.Where(p=>p.Name!="Bebê" || s.Facts.GetValueOrDefault("child")).ToArray();
        var queue=roster.Select((p,i)=>new {p.Name, Birthday=p.Season==s.Season && Birthday(p,s)==s.Day,
            Rotation=(i+roster.Length-(h.Date*6%roster.Length))%roster.Length,
            Where=places.GetValueOrDefault(p.Name)})
            .OrderByDescending(x=>x.Birthday).ThenBy(x=>x.Rotation).ToList();
        // A rotação avança seis nomes por dia, sem deixar aniversariantes de fora. Mantenha as visitas
        // indisponíveis com o motivo e complete as vagas com pessoas em locais públicos.
        var selected=queue.Where(v=>v.Rotation<6 || v.Birthday).ToList();
        int budget=Math.Max(0,6-selected.Count(v=>v.Where?.Access==VillagerAccess.Public));
        var visits=selected.Concat(queue.Where(v=>!selected.Contains(v) && v.Where?.Access==VillagerAccess.Public)
            .OrderByDescending(v=>v.Where!.Observed).Take(budget))
            .OrderByDescending(x=>x.Birthday).ThenByDescending(x=>x.Where?.Observed==true)
            .ThenBy(x=>x.Where?.Place,StringComparer.Ordinal).ToList();
        var gifts=Allocate(visits.Where(v=>v.Where?.Access==VillagerAccess.Public && !h.IsDone(Key("gift/"+v.Name))).Select(v=>v.Name),s,places,h.IngredientReservations);
        if (h.Faithful) return new(JourneyFaithful.Tasks(h,s),gifts);
        var tasks=new List<DailyTask>();
        void Chore(string key,string title,string why,int priority) => tasks.Add(new(Key(key),title,why,priority));
        if (s.Stamina>=0 && s.Stamina<=(s.Options.HardMode ? 30 : 15) || s.Fatigue>=75)
            Chore("rest","Recuperar energia","Pouca energia ou fadiga alta. Faça uma pausa antes de usar ferramentas.",0);
        if(s.Facts.GetValueOrDefault("fridgeOffer")) Chore("fridgeOffer","TV · geladeira maior",
            "Confira a oferta na TV e encomende pelo telefone da pousada se quiser a segunda página. Custa 8.000 G.",18);
        if(s.Facts.GetValueOrDefault("bedOffer")) Chore("bedOffer","TV · cama de casal",
            "Confira a oferta na TV e encomende pelo telefone da pousada. Custa 10.000 G.",18);
        foreach(var (key,name) in new[]{("fridge","geladeira"),("bed","cama")})
            if(s.Values.TryGetValue(key+"Due",out int due) && due<=h.Date)
                Chore(key+"Due","Receber a "+name,"A entrega já pode ocorrer. Acompanhe a visita de Zack.",19);
        tasks.AddRange(JourneyRoutine.Tasks(h,s));
        // Mesma chave da rotina real para que a previsão nunca duplique a rega ou a colheita.
        // A previsão não constitui evidência de conclusão.
        foreach(var goal in AgriculturePlanner.Goals(h.Id,h.FarmToken,h.Date))
        {
            var kind=goal.Id.Split('/')[^1];
            string key=kind is "water" or "harvest" ? Key(kind) : goal.Id;
            int existing=tasks.FindIndex(t=>t.Key==key);
            if(existing>=0)
                tasks[existing]=tasks[existing] with {Reason=tasks[existing].Reason+"\n"+goal.Label+"."};
            else tasks.Add(new(key,goal.Label,"Previsão do plano agrícola escolhido. Confira o terreno e marque após realizar.",
                24,Routine:true,Later:s.Weather is 3 or 4));
        }
        foreach (var p in h.Personal.Where(p=>p.Repeat ? p.Date<=h.Date : p.Date==h.Date))
            tasks.Add(new(Key(p.Id),p.Label,p.Repeat ? "Objetivo pessoal diário" : "Objetivo pessoal de hoje",22,Routine:p.Repeat));

        // As etapas mantêm o ID do roteiro, mesmo quando reagendadas. A confirmação vale para a meta inteira.
        var today=JourneyReschedule.Today(h,s);
        bool festival=Events.Any(e=>e.Id.StartsWith("festival-") && Occurs(e,s.Year,s.Season,s.Day));
        foreach(var g in today)
        {
            int start=g.StartMinute??-1, end=g.EndMinute??-1;
            bool proposal=Proposal(g);
            if (g.Id=="master-514" && s.Married!=true || proposal && Committed(s)) continue;
            bool closed=Market(g) && (festival || s.Weekday is 0 or 2 || s.Minute<480 || s.Minute>=1080);
            string why=proposal ? Marriage(h,s) : closed ? "Supermercado fechado. Previsão de abertura em "+NextMarket(s)+"." :
                g.Spoiler ? "Consulte a ficha da etapa para revelar o conteúdo." : g.Details;
            bool delayed=JourneyReschedule.Delayed(h,g);
            string title=proposal ? "Revisar antes do pedido" : g.Spoiler ? "Etapa especial do roteiro" : g.Title;
            tasks.Add(new(g.Id,(delayed ? "Retomar · " : "")+title,
                h.Route+" · "+JourneyReschedule.Describe(h,g)+why,end>=0 ? 8 : g.Id.StartsWith("routine-") ? 45 : 25,start,end,
                Automatic:JourneyReschedule.Automatic(h,g,s),Later:closed || proposal || Clock(start)>Clock(s.Minute) || end>=0 && Clock(s.Minute)>=Clock(end),Goal:g));
        }
        if (!Committed(s) && !today.Any(Proposal))
            tasks.Add(new(Key("marriage"),"Antes de assumir um compromisso",Marriage(h,s),70,Later:true));
        // Uma oportunidade prevista no calendário ainda depende das condições descritas na ficha.
        foreach(var e in Events.Where(e=>e.Scheduled && Occurs(e,s.Year,s.Season,s.Day) && !ReviewEvent(e,s)))
        {
            var end=e.EndMinute;
            tasks.Add(new(Key(e.Id),e.Id.StartsWith("festival-") ? e.Title : "Oportunidade especial",e.Place+" · "+e.Requirements,
                6,e.StartMinute,end,Event:e.Id,Later:e.StartMinute>=0 && Clock(e.StartMinute)>Clock(s.Minute) || end>=0 && Clock(s.Minute)>Clock(end)));
        }
        foreach (var v in visits)
        {
            bool visit=v.Where?.Access==VillagerAccess.Public;
            string reason=v.Where?.Tooltip ?? "Local incerto. Consulte a rotina antes de sair.";
            if (!visit) reason="Visita adiada · "+reason;
            var gift=gifts.FirstOrDefault(g=>g.Person==v.Name);
            if(h.Peaks.ContainsKey(v.Name) && s.Affection.GetValueOrDefault(v.Name,65535)<65535)
                reason+="\nManutenção · o recorde anterior continua válido.";
            string prep=gift==null ? "" : $"\n{gift.From} · {gift.Gift.Name}. {gift.Gift.Obtain}";
            if (!GiftAtCap(v.Name,s) || h.IsDone(Key("gift/"+v.Name)))
                tasks.Add(new(Key("gift/"+v.Name),(v.Birthday ? "Aniversário · presentear " : "Presentear · ")+v.Name,
                    reason+prep,v.Birthday ? 10 : v.Where?.Observed==true ? 17 : 34,Person:v.Name,Later:!visit,
                    Automatic:h.AutoGoals.Contains(Key("gift/"+v.Name)) && h.IsDone(Key("gift/"+v.Name))));
            tasks.Add(new(Key("talk/"+v.Name),"Conversar · "+v.Name,reason,36,Person:v.Name,Later:!visit,
                Automatic:h.AutoGoals.Contains(Key("talk/"+v.Name)) && h.IsDone(Key("talk/"+v.Name))));
        }
        if (s.Berries<10) Chore("berries","Buscar Power Berries",$"Contador atual · {s.Berries}/10. Confira as fontes ainda disponíveis.",57);
        if (s.Recipes<64) Chore("recipes","Descobrir uma receita",$"Receitas registradas · {s.Recipes}. Verifique os utensílios e ingredientes.",58);
        if (s.FarmScore!=100)
            Chore("season",new[]{"Planejar sementes e rega","Reservar colheitas para receitas","Preparar forragem para o inverno","Revisar ferramentas e explorar a mina do lago"}[s.Season],
                "Sugestão do Aurora para a estação. Confira as metas de progresso.",60);
        // Priorize tarefas acionáveis e pendentes. Um prazo que vence na próxima hora recebe prioridade 1,
        // logo depois do alerta de descanso, que tem prioridade 0.
        return new(tasks.OrderBy(t=>t.Later).ThenBy(t=>h.IsDone(t.Key) || t.Automatic).ThenBy(t=>t.End>=0 && Clock(t.End)-Clock(s.Minute)<=60 ? 1 : t.Priority)
            .ThenBy(t=>t.End<0 ? int.MaxValue : t.End).ToList(),gifts);
    }
    /// <summary>Ordena o período da madrugada após a noite do mesmo dia agrícola.</summary>
    internal static int Clock(int minute) => minute is >=0 and <360 ? minute+1440 : minute;
    /// <summary>Isola o pedido de casamento do roteiro Mestre para submetê-lo à decisão do jogador.</summary>
    internal static bool Proposal(RouteGoal g) => g.Id=="master-508b";
}
