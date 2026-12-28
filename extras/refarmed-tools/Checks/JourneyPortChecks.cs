using System.Buffers.Binary;
using System.Text.Json;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.JourneyPlanner;

/// <summary>Verifica as consequências das opções do ReFarmed sobre preços, animais, amizades e recomendações
/// da Jornada.</summary>
internal static class JourneyPortChecks
{
    /// <summary>Associa a falha à configuração ou à integração com o port que motivou a
    /// expectativa.</summary>
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Jornada 2.2 · "+name);
    }

    /// <summary>Compara leituras e metas para configurações distintas, incluindo os registros legados dos
    /// duendes.</summary>
    internal static void Run()
    {
        // Inclua comentários, espaços e uma chave repetida para reproduzir um arquivo editado pelo launcher.
        var options=PortOptions.Parse(["# comentário","hardmode=0","hardmode = 1 ; ativo","clock24=1",
            "clockminutes=1","clockspeed=80","petstats=1","dogfollow=1","horsetown=1","festivalwool=1",
            "bagstack=1","giftback=1","queenbed=1","bigfridge=1","shopcount=1","swapitem=1","shipopen=1",
            "spritehire=1","spritespeed=4","spriteskill=3"]);
        Check(options.HardMode && options.Clock24 && options.ClockMinutes && options.ClockRate==1 &&
            options.PetStats && options.DogFollow && options.HorseTown && options.FestivalWool && options.QueenBed &&
            options.GiftBack && options.ShopCount && options.BagStack && options.BigFridge && options.SwapItem &&
            options.ShipOpen && options.PriceKnown && options.Warning=="","opções do launcher");
        // Teste valores ímpares, preços mínimos e o teto de compra para revelar diferenças de arredondamento.
        Check(options.Buy(101)==151 && options.Buy(30000)==32767 && options.Sell(25)==17 &&
            options.Sell(1)==1 && options.Sell(0)==0 && options.Sell(-1)==-1,"preços difíceis");
        Check(PortOptions.Parse(["game_lang=ja","clockspeed=0","hardmode=?"]) is
            { Clock24:true, ClockSpeed:100, PriceKnown:false, Warning.Length:>0 },"opções ilegíveis");
        Check(PortOptions.Parse([]) is { ClockSpeed:100, HardMode:false, Clock24:false },"instalação padrão");
        Check(options is { SpriteHire:true, SpriteSpeed:4, SpriteSkill:3, SpriteWeekCost:1000, SpriteMonthCost:1500 } &&
            new PortOptions() is {SpriteWeekCost:200, SpriteMonthCost:450},"preços de contratação");
        // Uma nova data de modificação sozinha não significa que as opções em uso ficaram desatualizadas.
        Check(!options.ChangedSinceConnection(options with {IniStamp=DateTime.UtcNow}) &&
            options.ChangedSinceConnection(options with {CropWalk=true}) &&
            options.ChangedSinceConnection(options with {HardMode=false}) &&
            options.ChangedSinceConnection(options with {ClockMinutes=false}) &&
            options.ChangedSinceConnection(options with {ClockSpeed=70}),"detecção seletiva de opções pendentes");
        Check(PanelCatalog.FormatTime(0,false)=="AM 12:00" && PanelCatalog.FormatTime(731,false)=="PM 12:11" &&
            PanelCatalog.FormatTime(1313,true)=="21:53","ciclo do relógio com minutos");

        var ram=new byte[PortProfile.RamSize];
        byte[] Read(int at,int size)=>ram.AsSpan(at,size).ToArray();
        void Half(int at,int value)=>BinaryPrimitives.WriteUInt16LittleEndian(ram.AsSpan(at),(ushort)value);
        void Word(int at,uint value)=>BinaryPrimitives.WriteUInt32LittleEndian(ram.AsSpan(at),value);
        JourneySnapshot Sample(PortOptions o)=>JourneyReading.Decode(Read,"aurora",options:o) ??
            throw new InvalidOperationException("Amostra recusada.");
        // As duas sequências ligam a posição real do duende ao ID dos atalhos gravados na ordem anterior.
        string[] names=["Chef","Nappy","Timid","Hoggy","Staid","Bold","Aqua"];
        string[] old=["Chef","Nappy","Hoggy","Timid","Aqua","Bold","Staid"];
        for(int i=0;i<7;i++)
        {
            int start=0x7A638+248*i;
            Half(start,0x176);
            Half(start+22,100+i);
            Half(start+174,50+i);
            Half(start+176,70+i);
            Half(start+178,90+i);
            Half(start+180,i+1);
            Half(start+184,0x42);
            foreach(int offset in new[]{22,174,176,178,180,184})
            {
                int address=start+offset, legacy=0x7A638+248*Array.IndexOf(old,names[i])+offset;
                var entry=PanelCatalog.Entries.Single(e=>e.Fields.Count==1 && e.Fields[0].Address==address);
                Check(entry.Name.StartsWith(names[i]+" ·") && entry.Id==$"field-None-{legacy:X}-2" &&
                    PanelCatalog.ResolveBindingAddress(entry.Id,legacy)==address &&
                    PanelCatalog.ResolveBindingAddress(entry.Id,address)==address,"atalho existente de "+names[i]);
            }
        }
        var helpers=Sample(options);
        Check(names.Select((name,index)=>helpers.Affection[name]==100+index).All(x=>x),"ordem dos sete duendes");
        Check(helpers.Values["harvestSkill:Hoggy"]==53 && helpers.Values["waterSkill:Aqua"]==76 &&
            helpers.Values["animalSkill:Staid"]==94 && helpers.Values["contractDays:Timid"]==3 &&
            helpers.Values["job:Bold"]==2,"contratos e habilidades");
        // Regrave o histórico antigo uma vez. A segunda leitura não deve permutar novamente os recordes.
        var migrated=JsonSerializer.Deserialize<JourneyHistory>("""{"Best":{"Hoggy":123,"Staid":145,"Karen":24000},"Done":{"5/gift/Hoggy":{"Date":5,"Minute":400,"Label":"Teste","Review":true}}}""")!;
        var reloaded=JsonSerializer.Deserialize<JourneyHistory>(JsonSerializer.Serialize(migrated))!;
        Check(reloaded.Best["Timid"]==123 && reloaded.Best["Aqua"]==145 && !reloaded.Best.ContainsKey("Hoggy") &&
            reloaded.Best["Karen"]==24000 && reloaded.Done["5/gift/Hoggy"].Review &&
            reloaded.IngredientReservations.Count==0 && reloaded.SavingsTarget==0,
            "corrigir uma única vez os máximos da versão anterior preservando revisões manuais");

        // Combine um sábado com estoque e vendas para cruzar as ofertas da TV e os preços no modo difícil.
        Half(0x70CF6,6);
        Half(0x70D06,1);
        Word(0x7AFB8,1);
        Half(0x759E4,0x106);
        Half(0x759E4+172,110);
        Word(0x70D30,0x800);
        Word(0x711FC,150000);
        Word(0x71200,25000);
        Half(0x712C0,3);
        Word(0x712C0+52,105);
        Half(0x711F8,34);
        Half(0x9C828,34);
        Half(0x9C830,0x7A);
        Half(0x9C834,2);
        Word(0x6C858,0x80030000);
        Half(0x30000+40*0x7A+18,25);
        Half(0x71A84,0x22);
        Half(0x71A88,100);
        var first=Sample(options);
        Check(first.Values["dogTraining"]==110 && !first.Facts["dogCalled"] && !first.Facts["dogTrained"],
            "assobiar sem resposta não implica cuidados");
        Word(0x759E4+52,0x20);
        Check(!Sample(options).Facts["dogCalled"] && Sample(options).Facts["dogTrained"],"treino sem assobio");
        Check(first.Facts["fridgeOffer"] && !first.Facts["bedOffer"] && !first.Values.ContainsKey("tool-id:34"),
            "prioridade da TV e sementes inválidas");
        Check(first.Values["income"]==150000 && first.Values["expenses"]==25000 &&
            first.Values["basketItems"]==3 && first.Values["basketGold"]==105 && first.Facts["binKnown"] &&
            first.Values["bin:122"]==2 && !Sample(new()).Facts["binKnown"],"saldo, cesta e pilha com arredondamento unitário");
        // Ative a segunda página da geladeira e confirme que seu conteúdo só aparece com o recurso
        // habilitado.
        Half(0x71A88,7);
        Half(0x9C180,0x8000);
        Half(0x9C000,0x7A);
        Half(0x9C004,3);
        var second=Sample(options);
        Check(second.Facts["bedOffer"] && second.Facts["fridgeDelivered"] && second.Values["tool-id:34"]==7 &&
            second.Storage[0x7A]==3 && second.Values["sale:122"]==17 && !Sample(new()).Storage.ContainsKey(0x7A),
            "geladeira ampliada ativa, oferta de cama e cotação");
        Half(0x9C182,1);
        Check(!Sample(options).Facts["bedOffer"] && Sample(options).Values["bedDue"]==3,"encomenda e previsão");
        Half(0x9C182,0x8001);
        Check(!Sample(options).Facts["bedOffer"] && Sample(options).Facts["bedDelivered"] &&
            !Sample(options).Values.ContainsKey("bedDue"),"cama entregue");
        // Mude apenas a quantidade guardada na segunda página para invalidar uma prévia de presentes já
        // calculada.
        Half(0x9C004,4);
        Check(second.BagToken!=Sample(options).BagToken,"segunda página invalida a prévia dos presentes");
        var h=new JourneyHistory { SavingsTarget=3000,IngredientReservations=new() { [0x7A]=1 } };
        var copy=JsonSerializer.Deserialize<JourneyHistory>(JsonSerializer.Serialize(h))!;
        Check(copy.SavingsTarget==3000 && Estimate(second,copy,new([],[])).Single() is {Surplus:2,Proceeds:34},
            "preferências da Jornada e venda de excedentes");
        Check(NextHeart(4999)==5000 && NextHeart(5000)==20000 && NextHeart(60000)==65535,"próximo nível");
        var places=new Dictionary<string,GameSession.VillagerReading>();
        // A opção de devolver presentes deve considerar os limites distintos de pretendentes e duendes.
        var capped=second with {Affection=new Dictionary<string,int>{{"Karen",65535},{"Chef",255}}};
        Check(Allocate(["Karen","Chef"],capped,places).Count==0 && Allocate(["Karen","Chef"],capped with {Options=new()},places).Count==2,
            "devolução de presente sem ganho para pretendente e duende");
        var item=JourneyBook.Gifts("Karen").First(g=>g.Id>0 && g.Id!=0x125 && g.Reaction==0).Id;
        var bag=second with {Bag=new Dictionary<int,int>{{item,1}},Storage=new Dictionary<int,int>()};
        Check(Allocate(["Karen"],bag,places,new Dictionary<int,int>{{item,1}}).Single().From=="Obter" &&
            Allocate(["Karen"],bag,places).Single().From=="Com você","reserva de ingredientes antes da rodada");
        var birthday=bag with {Season=2,Day=15,PlayerBirthdayDay=7,PlayerBirthdaySeason=2};
        var repeated=birthday with {Facts=new Dictionary<string,bool>{{"gifted:Karen",true}}};
        Check(GiftNotice("Karen",0,birthday).Contains("Aniversário") &&
            GiftNotice("Karen",0,repeated).Contains("Já recebeu") && GiftNotice("Karen",4,capped).Contains("negativo") &&
            Allocate(["Karen"],repeated,places).Count==0,"aniversário, repetição e presente negativo");
        // O limite de pontos e a sugestão de presente não comprovam entrega. A rotina precisa do sinal
        // do jogo.
        var history=new JourneyHistory();
        history.Observe(capped,false);
        JourneyRoutine.Observe(history,capped,null);
        Check(!history.IsDone(DayKey(history,"gift/Karen")),"devolução não marca entrega");
        history.Observe(repeated,false);
        JourneyRoutine.Observe(history,repeated,capped);
        Check(history.IsDone(DayKey(history,"gift/Karen")),"sinal do jogo confirma a entrega");
        // Aumente o estoque uma unidade por vez. A reserva tem prioridade, seguida pelo presente e pelo
        // excedente vendável.
        var priced=bag with {Values=new Dictionary<string,int>{{"sale:"+item,70}}};
        history.IngredientReservations[item]=1;
        StockEstimate Forecast(JourneySnapshot snapshot)=>Estimate(snapshot,history,
            new([],Allocate(["Karen"],snapshot,places,history.IngredientReservations))).Single(x=>x.Item==item);
        Check(Forecast(priced) is {Reserve:1,Gifts:0,Surplus:0,Proceeds:0} &&
            Forecast(priced with {Bag=new Dictionary<int,int>{{item,2}}}) is {Reserve:1,Gifts:1,Surplus:0,Proceeds:0} &&
            Forecast(priced with {Bag=new Dictionary<int,int>{{item,3}}}) is {Reserve:1,Gifts:1,Surplus:1,Proceeds:70} &&
            Forecast(priced with {Bag=new Dictionary<int,int>()}) is {Missing:1,Proceeds:0},
            "ingrediente, presente e venda não compartilham uma unidade");
        // Cruze os limites da proteção de lã no outono e confira também o texto de acompanhamento do
        // cachorro.
        var sheep=second with {Season=2,Day=14,Values=new Dictionary<string,int>{{"dog",1},{"sheep",1},{"barnAnimals",1},
            {"woolSheep",1},{"tool-id:27",1}}};
        h.Observe(sheep,false);
        var tasks=JourneyRoutine.Tasks(h,sheep).ToArray();
        Check(tasks.Any(t=>t.Key.EndsWith("/protectWool")) && !tasks.Any(t=>t.Key.EndsWith("/shear")) &&
            tasks.Any(t=>t.Reason.Contains("Três assobios")) &&
            JourneyRoutine.Tasks(h,sheep with {Day=13}).Any(t=>t.Key.EndsWith("/shear")) &&
            JourneyRoutine.Tasks(h,sheep with {Day=21}).Any(t=>t.Key.EndsWith("/protectWool")) &&
            JourneyRoutine.Tasks(h,sheep with {Day=22}).Any(t=>t.Key.EndsWith("/shear")),"proteção de lã e acompanhamento");
        // Sem a lista do caixote, a variação do saldo deve corresponder ao preço de uma unidade no modo
        // difícil.
        var before=second with {Bag=new Dictionary<int,int>{{0x7A,1}},
            Values=new Dictionary<string,int>{{"area",1},{"inHand",0x7A},{"shippingGold",0}}};
        var after=second with {Values=new Dictionary<string,int>{{"area",1},{"inHand",0},{"shippingGold",17}},
            Facts=new Dictionary<string,bool>()};
        h=new();
        h.Observe(after,false);
        JourneyRoutine.Observe(h,after,before);
        Check(h.IsDone(DayKey(h,"shipOre")),"depósito difícil sem lista confirmada");
        TestPlan();
        Console.WriteLine("Jornada 2.2 · opções do launcher, economia, presentes, duendes e plano agrícola verificados.");
    }

    /// <summary>Confere a integração de metas de plantio e reservas com o planejamento diário.</summary>
    private static void TestPlan()
    {
        var savedPath=AgriculturePlanner.Storage;
        var path=Path.Combine(Path.GetTempPath(),"aurora-jornada-"+Guid.NewGuid().ToString("N"));
        var h=new JourneyHistory();
        var s=new JourneySnapshot{Year=1,Season=0,Day=1,Minute=360,Weekday=0,Weather=0,FarmToken="A",ToWater=2,ToHarvest=0};
        h.Observe(s,false);
        var input=new AgricultureInput(h.Id,h.FarmToken,h.Date,5000,false,false,1,
            Enumerable.Repeat(true,AgriculturePlanner.Size).ToArray());
        var layout=AgricultureLayout.Empty with { Beds=[new(0,0x22,AgricultureBed.Open,true)] };
        var places=new Dictionary<string,GameSession.VillagerReading>();
        try
        {
            // Só o plano publicado pode enriquecer a rotina do dia. Uma previsão nunca substitui a
            // observação de conclusão.
            AgriculturePlanner.Storage=path;
            AgriculturePlanner.Save(input,layout);
            Check(!Build(h,s,places).Tasks.Any(t=>t.Key.StartsWith("agri/")),"rascunho fora do checklist");
            AgriculturePlanner.Save(input,layout,apply:true);
            var first=Build(h,s,places);
            Check(first.Tasks.Single(t=>t.Key.EndsWith("/water")).Reason.Contains("Plano ·") &&
                !first.Tasks.Single(t=>t.Key=="agri/0/plant").Automatic,"previsão sem duplicar ou concluir rega e plantio");
            var later=s with {Day=5,ToWater=null};
            h.Observe(later,false);
            Check(!Build(h,later,places).Tasks.Single(t=>t.Key.EndsWith("/harvest")).Automatic,
                "estimativa não comprova colheita");
            AgriculturePlanner.Save(input,layout,withdraw:true);
            Check(!Build(h,later,places).Tasks.Any(t=>t.Key.EndsWith("/harvest")),"retirar somente previsões");
        }
        finally
        {
            AgriculturePlanner.Storage=savedPath;
            string dir=Path.Combine(path,"agricultura");
            if(Directory.Exists(dir))
            {
                File.Delete(Path.Combine(dir,h.Id+"-0.json"));
                Directory.Delete(dir);
                Directory.Delete(path);
            }
        }
    }
}
