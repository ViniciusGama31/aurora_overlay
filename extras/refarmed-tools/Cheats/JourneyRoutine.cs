using static Refarmed.Tools.Cheats.JourneyPlanner;

namespace Refarmed.Tools.Cheats;

// Rotinas editoriais a partir dos detonados, Itens e Cuidando da Fazenda.
// O catálogo do roteiro continua independente desta lista renovada por data.
/// <summary>
/// Cuidados que se renovam diariamente de acordo com o estágio da fazenda e o equipamento disponível.
/// </summary>
internal static class JourneyRoutine
{
    /// <summary>Referência de coleta silvestre por produto e estação.</summary>
    private sealed record Forage(int Season, int Item, string Name, string Where);
    private static readonly Forage[] Wild =
    [
        new(0,0x58,"broto de bambu","Nos arredores da fonte termal."),
        new(0,0x5D,"erva azul","Perto da fonte termal e da casa de Gotz."),
        new(1,0x5E,"erva vermelha","Perto da fonte termal e da casa de Gotz. Reserve o que quiser guardar."),
        new(2,0x57,"maçã","Debaixo da árvore da fazenda."),
        new(2,0x59,"uva silvestre","Procure na colina da montanha."),
        new(2,0x5A,"cogumelo","Na montanha e perto de Gotz."),
        new(2,0x5B,"cogumelo venenoso","Perto de Gotz. Separe para vender e evite consumir."),
        new(2,0x5C,"trufa","Procure na montanha. Confira se já consegue chegar até ela."),
        new(2,0x5F,"erva verde","Perto da fonte termal e da casa de Gotz.")
    ];
    // Os grupos reúnem as variantes aceitas pelas regras de coleta na mão e, no caso do minério, de envio.
    private static readonly int[] Ore = [0x60,0x61,0x62,0x7A,0x7B,0x7C];
    private static readonly int[] Eggs = [0x122,0x123,0x124,0xE8];

    // Lembrar somente observações do dia. Nunca inferir uma coleta do estoque inicial,
    // de uma transferência entre inventários ou de um aumento de dinheiro.
    /// <summary>
    /// Reconhece evidências apenas na fazenda e no dia atuais. Tarefas automáticas podem reabrir ao aparecer
    /// trabalho novo.
    /// </summary>
    internal static bool Observe(JourneyHistory h, JourneySnapshot s, JourneySnapshot? previous)
    {
        if (h.Date != JourneyHistory.DayIndex(s.Year,s.Season,s.Day) || h.FarmToken!=s.FarmToken) return false;
        if (h.Minute!=s.Minute || h.Minute is <0 or >=1440) return false;
        bool changed=false;
        // Seen registra que houve trabalho no dia. Mark registra a conclusão e preserva marcações anteriores.
        void Seen(string key) => changed |= h.TodayObserved.Add(key);
        void Mark(string key, string label)
        {
            string id=DayKey(h,key);
            if (h.Done.ContainsKey(id)) return;
            h.Skipped.Remove(id);
            h.Done[id]=new(h.Date,h.Minute,label);
            h.AutoGoals.Add(id);
            changed=true;
        }
        // Só reabra conclusões automáticas. A confirmação manual do jogador continua valendo.
        void Reopen(string key)
        {
            string id=DayKey(h,key);
            if (!h.IsDone(id) || !h.AutoGoals.Remove(id)) return;
            h.Done.Remove(id);
            changed=true;
        }
        // Um terreno vazio já pode ter zero pendências. Exija evidência de canteiros ou atividade no dia.
        if(s.ToWater>0) { Seen("water"); Reopen("water"); }
        if(s.ToWater==0 && (h.TodayObserved.Contains("water") || s.Values.GetValueOrDefault("watered")>0))
            Mark("water","Rega externa em dia");
        if(s.ToHarvest>0) { Seen("harvest"); Reopen("harvest"); }
        if(s.ToHarvest==0 && h.TodayObserved.Contains("harvest"))
            Mark("harvest","Sem colheita madura restante");

        // Com contadores de surgimento disponíveis, a tarefa exige recolher todas as unidades daquele
        // produto.
        foreach (var item in Wild.Where(i=>i.Season==s.Season))
        {
            int total=s.Values.GetValueOrDefault("spawn:"+item.Item);
            int picked=s.Values.GetValueOrDefault("picked:"+item.Item,-1);
            if (total>0 && picked==total) Mark("pick/"+item.Item,"Colher "+item.Name);
        }
        if (s.Values.GetValueOrDefault("eggsLeft")>0) Seen("eggs");
        if (s.Values.GetValueOrDefault("eggsLeft",-1)==0 && h.TodayObserved.Contains("eggs"))
            Mark("eggs","Recolher ovos");
        if (s.Facts.GetValueOrDefault("riding") && s.Facts.GetValueOrDefault("horseGrown"))
            Mark("ride","Montar no cavalo");
        foreach(var person in VillagerOverlay.People)
        {
            if(s.Facts.GetValueOrDefault("talked:"+person.Name)) Mark("talk/"+person.Name,"Conversa · "+person.Name);
            if(s.Facts.GetValueOrDefault("gifted:"+person.Name)) Mark("gift/"+person.Name,"Presente · "+person.Name);
        }
        // Uma diferença de estoque só tem significado quando as amostras pertencem à mesma partida e data.
        if (previous is { } p && p.FarmToken==s.FarmToken && p.Year==s.Year && p.Season==s.Season &&
            p.Day==s.Day && Clock(p.Minute)<=Clock(s.Minute))
        {
            int area=s.Values.GetValueOrDefault("area",-1);
            bool sameArea=area>0 && p.Values.GetValueOrDefault("area")==area;
            // O item precisa surgir na mão e aumentar a contagem na mochila sem reduzir o estoque guardado.
            // Exigir a mesma área evita interpretar a entrada em outro mapa como coleta.
            bool Picked(int id) => sameArea && s.Values.GetValueOrDefault("inHand")==id &&
                p.Values.GetValueOrDefault("inHand")!=id &&
                s.Bag.GetValueOrDefault(id)>p.Bag.GetValueOrDefault(id) &&
                s.Storage.GetValueOrDefault(id)>=p.Storage.GetValueOrDefault(id);
            foreach(var item in Wild.Where(i=>i.Season==s.Season))
                if (!s.Values.ContainsKey("spawn:"+item.Item) &&
                    (item.Item==0x57 ? area==1 : s.Facts.GetValueOrDefault("inMountain")) && Picked(item.Item))
                    Mark("pick/"+item.Item,"Colher "+item.Name);
            if(s.Facts.GetValueOrDefault("inMine") && p.Facts.GetValueOrDefault("inMine") && Ore.Any(Picked))
                Mark("mine","Obter minério na mina");
            if(!s.Values.ContainsKey("eggsLeft") && area is 1 or 4 && Eggs.Any(Picked)) Mark("eggs","Recolher ovos");
            // A queda da quantidade de lã só é evidência de tosquia quando o tamanho do rebanho se mantém.
            if(s.Values.GetValueOrDefault("woolSheep",-1)==0 && p.Values.GetValueOrDefault("woolSheep")>0 &&
                s.Values.GetValueOrDefault("sheep")>0 && s.Values["sheep"]==p.Values.GetValueOrDefault("sheep") &&
                area is 1 or 5 && sameArea)
                Mark("shear","Tosquiar ovelhas com lã pronta");
            if(s.Values.TryGetValue("shippingGold",out var gold) && p.Values.TryGetValue("shippingGold",out var before) && gold>before)
            {
                Mark("ship","Depositar produtos no caixote");
                // A lista de itens é opcional no port. Sem ela, aceitar apenas
                // a saída de uma unidade da mão acompanhada pelo valor exato.
                bool Sent(int id)
                {
                    if (s.Facts.GetValueOrDefault("binKnown") && p.Facts.GetValueOrDefault("binKnown"))
                        return s.Values.GetValueOrDefault("bin:"+id)>p.Values.GetValueOrDefault("bin:"+id);
                    int price=id switch
                    {
                        0x57 or 0x58 or 0x59 or 0x61 or 0x62 => 50, 0x5A => 70,
                        0x5B or 0x5D or 0x5E or 0x5F => 100, 0x5C => 500, 0x60 => 40,
                        0x7A => 25, 0x7B => 20, 0x7C => 15, _ => -1
                    };
                    return sameArea && area is 1 or 4 or 5 && s.Options.PriceKnown && price>0 && gold-before==s.Options.Sell(price) &&
                        p.Values.GetValueOrDefault("inHand")==id && s.Values.GetValueOrDefault("inHand",-1)==0 &&
                        s.Bag.GetValueOrDefault(id)+1==p.Bag.GetValueOrDefault(id) &&
                        s.Storage.GetValueOrDefault(id)==p.Storage.GetValueOrDefault(id);
                }
                if(Ore.Any(Sent)) Mark("shipOre","Enviar minério para venda");
                if(Wild.Any(i=>i.Season==s.Season && Sent(i.Item))) Mark("shipWild","Enviar coleta da estação");
            }
        }
        // Ausência de leitura mantém a situação anterior. Um indicador explicitamente falso permite reabrir.
        foreach(var t in List(h,s))
        {
            if (t.Evidence is not string flag || !s.Facts.TryGetValue(flag,out bool complete)) continue;
            if (complete) Mark(t.Key,t.Title);
            else Reopen(t.Key);
        }
        return changed;
    }

    /// <summary>Descrição da tarefa recorrente e do indicador opcional que permite confirmá-la no jogo.</summary>
    private sealed record Chore(string Key,string Title,string Reason,int Priority,
        string? Evidence=null,bool Optional=false);

    /// <summary>
    /// Seleciona cuidados aplicáveis à situação atual e mantém atividades já observadas para consulta no fim
    /// do dia.
    /// </summary>
    private static IEnumerable<Chore> List(JourneyHistory h, JourneySnapshot s)
    {
        int Count(string key)=>s.Values.GetValueOrDefault(key);
        bool Tool(int id)=>Count("tool-id:"+id)>0;
        // Preserve a tarefa na lista depois de concluída, mesmo quando a condição que a criou desapareceu.
        bool Was(string key)=>h.TodayObserved.Contains(key) || h.Done.ContainsKey(DayKey(h,key));
        if(Count("dog")>0)
        {
            yield return new("dog","Pegar o cachorro no colo","Pegue o cachorro e coloque-o no chão.",19,"dogHeld");
            yield return new("dogCall","Chamar o cachorro","Assobie perto do cachorro e espere que ele responda." +
                (s.Options.DogFollow ? " Três assobios seguidos ativam ou desativam o acompanhamento." : ""),19,"dogCalled");
            if(s.Facts.GetValueOrDefault("dogGrown"))
                yield return new("train",s.Options.DogFollow ? "Treinar o cachorro" : "Treinar com a bola",
                    (s.Options.DogFollow ? "Jogue a bola ou deixe o cachorro acompanhar você na mesma área até registrar o treino." :
                    "Se já tiver a bola, brinque com o cachorro adulto.") +
                    (s.Values.TryGetValue("dogTraining",out int training) ? $" Treino atual · {training}/255." : ""),48,"dogTrained",true);
        }
        if(Count("horse")>0)
        {
            yield return new("horseCall","Chamar o cavalo","Assobie por perto e aguarde a resposta do cavalo.",19,"horseCalled");
            if(s.Facts.GetValueOrDefault("horseGrown"))
                yield return new("ride","Montar no cavalo",s.Options.HorseTown ?
                    "Dê uma volta com o cavalo adulto. O launcher permite cavalgar até a vila." :
                    "Dê uma volta pela fazenda com o cavalo adulto.",46,null,true);
            if(Tool(28) || s.Facts.GetValueOrDefault("horseBrushed") || Was("brush"))
                yield return new("brush","Escovar o cavalo","Equipe a escova e use ao lado do cavalo.",19,"horseBrushed");
        }
        if(Count("hens")>0)
        {
            yield return new("hens","Alimentar as galinhas","Confira a ração das galinhas adultas e os comedouros.",20,"hensFed");
            if(!s.Values.ContainsKey("eggsLeft") || Count("eggsLeft")>0 || Was("eggs"))
                yield return new("eggs","Recolher ovos"+(Count("eggsLeft")>0 ? " · faltam "+Count("eggsLeft") : ""),
                    "Recolha os ovos disponíveis. Reserve um para incubar se houver espaço.",23);
        }
        if(Count("barnAnimals")>0)
        {
            yield return new("barnFeed","Alimentar vacas e ovelhas","Confira todos os animais do celeiro.",20,"barnFed");
            yield return new("barnTalk","Conversar com o rebanho","Fale com cada vaca e ovelha.",21,"barnTalked");
            if(Tool(28)) yield return new("barnBrush","Escovar o rebanho","Cuide de cada animal do celeiro.",47,"barnBrushed",true);
            if(Count("milkCows")>0 && Tool(26) || Was("milk"))
                yield return new("milk","Ordenhar as vacas","Use a ordenhadeira nas vacas aptas a produzir.",22,"cowsMilked");
            // Com a regra de proteção de lã do port, a recomendação de reserva substitui a tosquia no
            // período.
            if(s.Options.FestivalWool && s.Season==2 && s.Day is >=14 and <=21 && Count("sheep")>0)
                yield return new("protectWool","Reservar lã para o festival",
                    "De 14 a 21 de outono os duendes preservam a lã. Evite tosquiar a ovelha que vai competir.",22);
            else if(Count("woolSheep")>0 && Tool(27) || Was("shear"))
                yield return new("shear","Tosquiar ovelhas com lã pronta","Use a tesoura apenas nas ovelhas prontas.",22);
        }
        if(Count("chickens")+Count("cows")+Count("sheep")>0)
            yield return new("care","Conferir a saúde dos animais","Confira doenças, gestação, comedouros e abrigo antes da noite.",23);
        if(Count("fish")>0)
            yield return new("pond","Alimentar os peixes","Coloque uma porção de ração no lago.",22,"fishFed");
        if(s.Facts.GetValueOrDefault("beehive"))
            yield return new("honey","Recolher o mel","Confira a colmeia da árvore na fazenda.",23,"honeyTaken");

        if(s.ToHarvest>0 || Was("harvest"))
            yield return new("harvest", s.ToHarvest switch { 1=>"Colher · 1 planta madura", >1=>$"Colher · {s.ToHarvest} plantas maduras", _=>"Colher as plantas maduras" },
                "Acompanhe o campo externo até não restarem plantas maduras.",21);
        if(s.ToWater>0 || Was("water") || Count("watered")>0)
            yield return new("water",s.ToWater switch { 1=>"Regar · 1 canteiro seco", >1=>$"Regar · {s.ToWater} canteiros secos", _=>"Regar os canteiros externos" },
                "O Aurora confere se há canteiros secos na área externa. Nova plantação pode reabrir a tarefa.",24);
        if(s.Facts.GetValueOrDefault("greenhouse"))
            yield return new("greenhouse","Cuidar da estufa","Confira o que precisa regar ou colher dentro da estufa.",24);

        foreach(var item in Wild.Where(i=>i.Season==s.Season))
        {
            // Zero indica ausência confirmada. Sem contagem conhecida (-1), sugira recolher uma unidade.
            int total=s.Values.GetValueOrDefault("spawn:"+item.Item,-1);
            if(total==0 && !Was("pick/"+item.Item)) continue;
            int amount=s.Values.GetValueOrDefault("picked:"+item.Item,-1);
            string count=total>0 && amount>=0 ? $" · {amount}/{total}" : "";
            yield return new("pick/"+item.Item,"Colher "+item.Name+count,item.Where+
                (total>0 ? " Recolha todas as unidades disponíveis hoje." : " Pegue pelo menos uma unidade."),30);
        }
        bool autumn=s.Season==2;
        if(s.Season!=3 || Was("shipWild"))
            yield return new("shipWild","Enviar coleta da estação","Coloque ao menos um item silvestre da estação no caixote. Reserve ingredientes e presentes.",38,null,autumn);
        yield return new("mine","Obter minério na mina",s.Season==3
            ? "Visite a mina do lago ou a da cachoeira. Guarde adamantita para as máquinas."
            : "Use a enxada na mina da cachoeira e pegue ao menos um minério. Descanse na fonte se precisar.",40,null,autumn);
        yield return new("shipOre","Enviar minério para venda","Deposite um minério excedente. Reserve o necessário para melhorias.",42,null,autumn);
        yield return new("ship","Depositar produtos no caixote",
            "Tente enviar a produção antes das 17h. O depósito pode ser recolhido depois, inclusive quando há festival. Não é confirmação de pagamento.",35);
        yield return new("tidy", Count("tool:axe")>=1 ? "Limpar o campo e cortar madeira" : "Limpar o campo e recolher galhos",
            "Abra espaço para plantar e guarde madeira para as ampliações. Use ferramentas de acordo com o nível.",52,null,true);
    }

    /// <summary>
    /// Converte a rotina em tarefas com identidade diária para que as marcações não sejam partilhadas entre
    /// datas.
    /// </summary>
    internal static IEnumerable<DailyTask> Tasks(JourneyHistory h, JourneySnapshot s)
    {
        foreach(var item in List(h,s))
        {
            string key=DayKey(h,item.Key);
            bool auto=h.AutoGoals.Contains(key) && h.IsDone(key);
            // A tempestade adia a recomendação sem apagar confirmações da rotina.
            bool storm=s.Weather is 3 or 4;
            string text=item.Reason;
            if(storm) text+=" Tempestade. Adie o que exigir sair de casa.";
            if(!auto && item.Evidence==null && !(item.Key.StartsWith("pick/") && s.Values.ContainsKey("spawn:"+item.Key[5..])))
                text+= item.Key.StartsWith("ship") ? " Se o depósito não for detectado, marque manualmente." :
                    item.Key=="mine" || item.Key=="eggs" || item.Key.StartsWith("pick/")
                    ? " O Aurora observa a coleta na mão. Se ela não aparecer, confirme aqui."
                    : item.Key is "water" or "harvest" or "shear" or "ride" ? " Confira na área da tarefa." : " Confirme manualmente.";
            yield return new(key,item.Title,text,item.Priority,Automatic:auto,Later:storm || item.Optional,Routine:true);
        }
    }
}
