namespace Refarmed.Tools;

public static partial class FaithfulCatalog
{
    // Ações compartilhadas apenas nos trechos em que cada guia as manda repetir. Estas rotinas não
    // usam o conjunto completo de cuidados do Aurora nem assumem a presença de animais na partida.
    private static void Animals(Book b, bool cows = false, bool sheep = false)
    {
        b.Daily("animals", "Cuidar do cachorro e do cavalo", "Cuide apenas dos animais que já estão na fazenda.");
        if (sheep)
            b.Daily("barn", "Tratar das vacas e ovelhas", "Confira os cuidados do rebanho presente.", needs: Needs.Barn);
        else if (cows)
            b.Daily("cows", "Tratar das vacas", "Cuide das vacas que já chegaram à fazenda.", needs: Needs.Cattle);
        b.Daily("chickens", "Cuidar das galinhas", "Confira o galinheiro se já houver aves.", needs: Needs.Chicken);
    }

    private static void Harvest(Book b)
    {
        b.Daily("harvest", "Colher as plantas maduras", "Confira o campo e recolha apenas o que amadureceu.", "harvest");
        b.Daily("sales", "Vender a colheita", "Se houve colheita, envie a produção destinada à venda. Confira as reservas do dia.");
    }

    private static void Water(Book b, bool grass = true)
    {
        b.Daily("water", "Regar os canteiros externos", "Regue as plantas que ainda precisarem de água.", "water");
        if (grass) b.Daily("grass", "Cortar o capim maduro", "Use a foice nos trechos de pasto prontos para o corte.");
    }

    private static void SpringForage(Book b)
    {
        b.Daily("bamboo", "Colher brotos de bambu", "Procure os brotos disponíveis na montanha.", "pick/88");
        b.Daily("blue", "Colher erva azul", "Recolha a erva azul disponível na região da montanha.", "pick/93");
        b.Daily("sell-wild", "Vender brotos e erva azul", "Coloque no caixote o que recolheu para vender.");
    }

    private static void Timber(Book b, bool requiresAxe = false)
        => b.Daily("logs", "Cortar troncos", "Use o machado capaz de cortar os troncos disponíveis.",
            needs: requiresAxe ? Needs.Axe : Needs.Always);

    private static void Normal(Book b)
    {
        b.Season(1, 0);
        // A apresentação da casa é composta. As verificações específicas continuam manuais mesmo que
        // uma versão anterior já tenha registrado o resumo normal-70.
        b.Edit("70", "Conhecer a casa e a vila", "Conheça os controles na estante e localize o diário junto à cama. O prefeito oferece uma visita à vila.");
        b.Step("70-tv", 2, "Ver a previsão na TV", "Confira o canal do tempo antes de sair.");
        b.Step("70-calendar", 2, "Consultar o calendário", "Localize os festivais desta primavera.");
        b.Step("70-tools", 2, "Separar as ferramentas", "Retire enxada, regador e machado do baú.");
        b.Note("70-tour", 2, "Passeio pela vila", "O guia sugere aceitar o passeio do prefeito para conhecer os moradores e serviços.");
        b.Step("80-plot", 2, "Abrir espaço para os dois canteiros", "Prepare uma área de 3 × 6. Deixe o centro de cada bloco livre para alcançar as oito mudas.");
        b.Edit("88", "Plantar dois canteiros de pepino", "Compre dois pacotes no supermercado e semeie um por canteiro. Reabasteça o regador para a primeira rega.");
        b.Note("90-bin", 2, "Coleta do dia", "O guia sugere depositar a coleta no caixote do galinheiro e aproveitar a pausa do relógio no interior.");
        b.Include("93");
        b.Edit("94", "Procurar a fruta da mina", "Tente encontrá-la descendo e cavando na mina.", last: 3);
        b.Include("95 97a 97b 669 100 104 107 110 112");
        b.Edit("112a", "Conseguir a primeira galinha", "Se já tiver 1.550 G no dia 11, o guia permite adiantar a compra prevista para o dia 12.",
            "Primavera 11 e panorama", first: 11);
        b.Step("112-feed", 11, "Comprar pelo menos cinco rações", "Compre a ração junto com a galinha. A presença da ave não confirma a compra.", through: 12);
        b.Include("113");
        b.Edit("116", "Festival de primavera", "O guia descreve um dia de rotina normal se ainda não houver cozinha para preparar biscoitos.", note: true);
        b.Include("119 675", "Texto e panorama com datas distintas");
        b.Include("120 122 123 126 128a 128b 132 132b 136 140 143");
        b.Include("46", "Meta da estação");
        b.Daily("dog", "Pegar o cachorro no colo", "Levante o cachorro e coloque-o no chão.", "dog", Needs.Dog);
        b.Daily("dog-call", "Assobiar para o cachorro", "Afaste-se e espere a resposta ao chamado.", "dogCall", Needs.Dog);
        b.Daily("brush", "Escovar o cavalo", "Depois de conseguir o potro e a escova, use-a ao lado dele.", "brush", Needs.Brush);
        b.Daily("horse-call", "Assobiar para o cavalo", "Chame o potro quando ele fizer parte da fazenda.", "horseCall", Needs.Horse);
        b.Daily("hens", "Alimentar as galinhas adultas", "Forneça uma ração por galinha adulta.", "hens", Needs.Hen);
        b.Daily("eggs", "Incubar ou vender os ovos", "Ocupe a incubadora com o primeiro ovo. Venda os demais enquanto ela estiver em uso.", needs: Needs.Eggs);
        Harvest(b);
        SpringForage(b);
        Water(b, false);
        b.Daily("tidy", "Limpar a fazenda", "Remova mato e galhos. Afaste as pedras ou quebre algumas, preservando pelo menos uma.", "tidy");

        b.Season(1, 1);
        b.Include("180 183 183w 183c 187 189 190");
        b.Include("tomate-11 tomate-15 tomate-19 tomate-23 tomate-27 milho-16 milho-20 milho-24 milho-28 abacaxi-22 abacaxi-28", "Colheitas previstas");
        b.Edit("197", "Festival do tomate", "A participação no torneio é opcional.", note: true);
        b.Edit("212", "Festival da vaca", "Se ainda não houver vaca para inscrever, a visita como espectador é opcional.", note: true);
        b.Include("204 215h 215b 215a 222 226 231 234");
        Animals(b);
        Harvest(b);
        b.Daily("red", "Recolher as ervas vermelhas", "Procure as ervas vermelhas disponíveis na montanha.", "pick/94");
        b.Daily("red-sale", "Vender as ervas vermelhas", "O guia reserva duas ervas vermelhas para a venda.");
        Timber(b);
        Water(b, false);
        b.Daily("tidy", "Terminar a limpeza da fazenda", "Retire os obstáculos restantes se ainda houver trabalho.", "tidy");
        b.Daily("cow-food", "Alimentar a primeira vaca", "Depois da compra, forneça a forragem.", needs: Needs.Cattle, from: 29, section: "Verão 28");
        b.Daily("cow-talk", "Conversar com a vaca", "Fale com ela diariamente assim que chegar.", needs: Needs.Cattle, from: 29, section: "Verão 28");

        b.Season(1, 2);
        b.Include("268 272a 272 276 279 279a 282 282b 285 288");
        b.Include("batata-6 batata-9 batata-12 batata-15 batata-18 batata-21 batata-24 batata-27 batata-30", "Colheitas previstas");
        b.Include("290-15 290-16 290-17 290-18 290-19 290-20", "Seis turnos da vindima");
        b.Include("713a", "Texto e panorama com datas distintas");
        b.Edit("314", "Festival da ovelha", "O guia não prevê uma ovelha apta nessa data.", note: true);
        b.Include("318 duas-vacas-13 duas-vacas-20 duas-vacas-25 uma-vaca-16 uma-vaca-22 uma-vaca-28 321");
        Animals(b, cows: true);
        b.Daily("ball", "Treinar uma devolução da bola", "Se já tiver a bola e o cachorro puder brincar, basta uma devolução por dia.",
            needs: Needs.GrownDog, section: "Outono 1");
        Harvest(b);
        b.Daily("forage", "Recolher alimentos silvestres", "Escolha entre guardar os alimentos na geladeira e vendê-los.");
        Water(b);

        b.Season(1, 3);
        b.Include("342 344 345 359", "Metas da estação");
        b.Include("358 359a 362 365 367 368 371 375a 375 379 382");
        Animals(b, sheep: true);
        b.Daily("forage", "Procurar alimentos", "Confira os locais de coleta disponíveis neste inverno.");
        Timber(b);
        b.Daily("winter-mine", "Visitar a mina de inverno", "Explore a mina do lago. O cesto ajuda a levar os minérios.");
        b.Note("352-fish", 1, "Pesca opcional", "O guia deixa a pesca a seu critério neste inverno.", 30, "Tarefas diárias");

        // Os anos seguintes têm intervalos inteiros com tarefas diárias e nenhuma meta datada.
        // Não preencher esses intervalos com o planejamento rumo aos 100%.
        for (int year = 2; year <= 3; year++)
        for (int season = 0; season <= 3; season++)
        {
            b.Season(year, season);
            switch ((year, season))
            {
                case (2, 0):
                    b.Include("418 419a 419e 419b 419c 419d 420 423 427 430 434 437 440 444a 444 447");
                    b.Daily("ride", "Montar no cavalo adulto", "Assim que ele crescer, faça um passeio por dia.", "ride", Needs.AdultHorse, section: "Orientação sobre o cavalo");
                    break;
                case (2, 1):
                    b.Include("463 466 483 488 491 498 502 506");
                    b.Edit("495", "Festival do tomate", "A participação continua opcional.", note: true);
                    break;
                case (2, 2): b.Include("532 521"); break;
                case (3, 0): b.Include("568 569 580"); break;
                case (3, 1): b.Include("594 595"); break;
            }
            Animals(b, sheep: true);
            if (season == 3)
            {
                Timber(b);
                continue;
            }
            Harvest(b);
            bool store = year == 2 && season < 2;
            b.Daily("forage", "Procurar alimentos", store ? "Guarde os alimentos encontrados na geladeira." : "Confira os locais de coleta da estação.");
            if (store) Timber(b);
            Water(b);
        }
        b.Ending = "O Normal termina no inverno do ano 3. A avaliação acontece na abertura do ano 4. Consulte as metas do seu histórico e as pendências separadamente.";
    }
}
