namespace Refarmed.Tools;

public static partial class FaithfulCatalog
{
    private static void Expert(Book b)
    {
        b.Season(1, 0);
        b.Edit("91a", "Financiar a primeira plantação", "Recuse o passeio. Procure os saquinhos de 10 G na mina até reunir 2.000 G.");
        b.Include("91b 96a 96b 96c 96d 96e 96f 96g 96h 101 101a 106a 106b 106c 112");
        b.Edit("117", "Comprar as sementes de verão", "Use os 16.200 G reservados para comprar com Won 16 pacotes de abacaxi e um de Pink Cat.");
        b.Note("85-budget", 30, "Projeção da primavera", "A previsão de lucro é de 50 mil G. O guia sugere aplicar a sobra em sementes ou na ampliação do galinheiro.");
        Animals(b);
        Harvest(b);
        b.Daily("coins", "Minerar em busca de moedas", "Procure os sacos de 10 G. Obter um minério não confirma esta tarefa.");
        SpringForage(b);
        Timber(b, requiresAxe: true);
        Water(b, false);
        b.Daily("tidy", "Limpar a fazenda", "Libere espaço na fazenda.", "tidy");

        b.Season(1, 1);
        b.Include("189 195 200");
        b.Include("449 451a 451b 451c", "Panorama do verão");
        b.Include("abacaxi-22 abacaxi-28", "Colheitas previstas");
        b.Include("206a 206b 211a 211b 150");
        b.Note("206-spending", 22, "Compras em aberto", "A narrativa também permite usar a primeira safra para a mochila, o cesto e o machado se ainda estiverem pendentes.", 23);
        b.Step("206-pasture", 22, "Semear capim para as vacas", "Reserve um pacote de grama por vaca adquirida.", through: 23);
        b.Edit("162", "Separar 5.000 G para o outono", "Reserve o dinheiro das batatas-doces antes de comprar sementes extras.", "Meta da estação");
        b.Note("183-budget", 30, "Projeção do verão", "O guia estima cerca de 120 mil G de lucro na estação.");
        Animals(b, cows: true);
        Harvest(b);
        b.Daily("red", "Recolher erva vermelha", "Recolha as ervas vermelhas e escolha se vai guardar ou vender.", "pick/94");
        b.Daily("mine", "Explorar a mina", "A mineração faz parte da coleta desta estação.");
        Timber(b);
        Water(b);

        b.Season(1, 2);
        b.Include("273");
        b.Include("safra-6 safra-9 safra-12 safra-15 safra-18 safra-21 safra-24 safra-27 safra-30", "Colheitas previstas");
        b.Include("279");
        foreach (var (id, day, quantity, target) in new[] { ("285", 10, 4, 4), ("291", 13, 4, 8), ("297a", 16, 2, 10) })
        {
            b.Edit(id, $"Chegar a {target} ovelhas", $"Adquira {quantity} ovelhas se ainda estiver seguindo a quantidade prevista.", "Panorama do outono");
            b.Step(id + "-grass", day, $"Plantar {quantity} pacotes de capim", "O aumento do pasto é separado da compra das ovelhas.", section: "Panorama do outono");
        }
        b.Include("297b 308a 308b 236 326");
        b.Edit("246", "Reservar 40.000 G para o inverno", "Separe os fundos para as máquinas e ferramentas.", "Meta da estação");
        b.Note("267-budget", 30, "Projeção do outono", "O lucro de 150 mil G é uma referência.");
        Animals(b, sheep: true);
        Harvest(b);
        b.Daily("forage", "Guardar a coleta da montanha", "Guarde os alimentos na geladeira. O roteiro interrompe a mineração no outono.");
        Timber(b);
        Water(b);
        b.Daily("greenhouse-water", "Regar os abacaxis da estufa", "Só depois da obra e do plantio dos quatro pacotes.",
            needs: Needs.Greenhouse, from: 21, section: "Outono 21");

        b.Season(1, 3);
        b.Include("winter-mayo winter-cheese winter-yarn 382 359 melhoria-17 melhoria-21 melhoria-25");
        b.Edit("417", "Balanço do primeiro ano", "O guia espera as máquinas, ampliações, ferramentas e criações completas. A projeção de inverno é de 200 mil G.",
            "Balanço", note: true);
        Animals(b, sheep: true);
        b.Daily("mine", "Minerar", "Recolha minério para a venda.", "mine");
        b.Daily("ship-ore", "Vender minério", "Envie minério para venda.", "shipOre");
        b.Note("375-logs", 1, "Madeira opcional", "Corte troncos se quiser.", 30, "Tarefas diárias");
        b.Ending = "O Expert cobre o primeiro ano. O texto final sugere completar as receitas e buscar sementes especiais no ano seguinte, sem calendário de tarefas.";
    }

    private static void Master(Book b)
    {
        b.Season(1, 0);
        b.Include("98a 98b 98c 103a 103b");
        b.Edit("103c", "Obter a primeira galinha", "Adquira uma galinha na granja.");
        b.Step("103-feed", 3, "Comprar ração", "Leve também ração para a galinha. O guia não especifica a quantidade.");
        b.Include("103d 108a 108b 108c 108d 108e");
        // A instrução de oferecer flores se renova. Uma única marca do antigo intervalo 103e não
        // comprova que Karen recebeu os presentes de cada dia.
        b.Edit("108f", "Possível encontro com Karen", "Se a segunda cena ocorrer, o guia recomenda falar sobre a fazenda ou a vida amorosa.",
            "Primavera 6", last: 6, note: true);
        b.Include("113 547a 547b 119 125 125b-12 125b-13 125b-14");
        b.Edit("128", "Festival de primavera", "O texto reforça os presentes para Karen, sem uma segunda entrega extra.", note: true);
        b.Include("134a 134b 139 561 561b 145 561c 151 157-27 157-28 157-29 168a 168b 174a");
        b.Edit("174b", "Reservar 3.500 G para o verão", "Guarde esse valor depois de adquirir as sementes.", "Meta da estação");
        b.Note("90-budget", 30, "Projeção da primavera", "Referência de 70 mil G de receitas e 65 mil G de gastos.");
        Animals(b);
        Harvest(b);
        b.Daily("mine", "Minerar conforme o equipamento", "Procure os sacos de 10 G até conseguir o cesto. Com ele, priorize prata, ouro e mystrile.");
        SpringForage(b);
        Timber(b);
        Water(b, false);
        b.Daily("tidy", "Limpar a fazenda", "Abra espaço e preserve algumas pedras.", "tidy");
        b.Daily("karen", "Oferecer duas Moondrops a Karen", "O guia começa no dia 3 e reitera a entrega no dia 14. Confira a disponibilidade das flores.",
            from: 3, to: 14, section: "Primavera 3 e 14");
        b.Note("89-fish", 2, "Pesca nas horas vagas", "O guia sugere pescar até as 22h ou, com a Mystic Berry, até a meia-noite.", 30, "Tarefas diárias");

        b.Season(1, 1);
        b.Include("248 253a");
        b.Edit("253b", "Sugestão de presente para Popuri", "Se tiver as flores e o aniversário for amanhã, o texto sugere embrulhar até oito Pink Cats.", note: true);
        b.Note("253-popuri", 3, "Presente opcional para Popuri", "Se o aniversário for hoje e tiver preparado flores ontem, o guia sugere entregá-las.");
        b.Include("258a 258b 263 574a 574b 269b");
        b.Note("258-anna", 6, "Flores para Anna", "O texto sugere iniciar os presentes de Pink Cat para Anna.");
        b.Edit("269", "Visitar o Festival da Vaca", "O dia 21 é a referência da narrativa. Converse com os participantes se o evento estiver disponível.", first: 21);
        b.Include("274a 274b 274c 280 286a 286b 286c 292-29 292-30 295a");
        b.Edit("295b", "Separar 8.000 G para o outono", "Custo de referência das sementes da próxima estação.", "Meta da estação");
        b.Note("240-budget", 30, "Projeção de verão", "A estimativa é de 170 mil G tanto para entradas quanto para saídas.");
        Animals(b, cows: true);
        Harvest(b);
        b.Daily("gift", "Presentear a pretendente escolhida", "A escolha é sua. O guia não fixa uma rodada de moradores.");
        b.Daily("red", "Recolher erva vermelha", "Recolha as ervas disponíveis para guardar.", "pick/94");
        b.Daily("flowers", "Guardar flores Pink Cat", "Separe algumas flores quando houver.");
        b.Daily("mine", "Minerar", "Inclua a mina na coleta de verão.");
        Timber(b);
        Water(b);
        b.Note("236-fish", 1, "Pesca opcional", "Se sobrar tempo, pesque até a meia-noite.", 30, "Tarefas diárias");

        b.Season(1, 2);
        b.Include("366 372 378 384 390 396a 396b 401a 401b");
        b.Include("406-15 406-16 406-17 406-18 406-19 406-20", "Seis turnos da vindima");
        b.Include("412a 412b 415 415b 415c 421a");
        b.Edit("421b", "Reservar dinheiro para o inverno", "Reserve fundos para as máquinas e para a cozinha.", "Meta da estação");
        b.Note("359-budget", 30, "Projeção de outono", "A previsão é de 200 mil G de receita e 90 mil G de gastos.");
        Animals(b, sheep: true);
        Harvest(b);
        b.Note("348-gift", 1, "Presentes opcionais", "O autor já trata o presente à pretendente como dispensável.", 30, "Tarefas diárias");
        b.Daily("forage", "Guardar a coleta da montanha", "Use a geladeira e o armário. O guia dispensa a mina nesta estação.");
        Timber(b);
        Water(b);
        b.Note("355-fish", 1, "Pesca no lago", "Se sobrar tempo, o guia sugere pescar no lago até a meia-noite. A média desejada é de dois peixes por dia.", 30, "Tarefas diárias");

        b.Season(1, 3);
        b.Include("winter-mayo winter-cheese winter-yarn 486a 486b 486c 486d 498 503");
        b.Edit("508a", "Chocolates de inverno", "O guia prevê pelo menos quatro presentes. Confira o resultado da partida.", note: true);
        b.Edit("508b", "Avaliar o pedido de casamento", "O panorama indica o dia 15. A narrativa admite antecipar o pedido para o dia 14 se conseguir encontrar a escolhida até as 15h. A decisão é sua.",
            "Inverno 14 e panorama", first: 14);
        b.Include("508c 514 519 525");
        b.Edit("530a", "Balanço de inverno", "O guia espera quatro frutas, três peixes lendários e as máquinas e utensílios do ano.", "Balanço", note: true);
        b.Edit("530b", "Estimativa no encerramento", "O saldo previsto fica entre 200 e 300 mil G. O valor não constitui uma meta obrigatória.", "Balanço", note: true);
        b.Daily("recipes", "Preparar novas receitas", "Se tiver os ingredientes, o guia sugere cozinhar antes dos trabalhos externos.");
        Animals(b, sheep: true);
        b.Daily("mine", "Minerar", "Recolha minério para a venda.", "mine");
        b.Daily("ship-ore", "Vender minério", "Envie minério para venda.", "shipOre");
        b.Daily("fish", "Pescar", "O autor prefere o oceano e sugere pescar até a meia-noite, exceto ao buscar o Angler.");
        b.Note("474-logs", 1, "Reserva de madeira", "Corte troncos somente se precisar.", 30, "Tarefas diárias");
        b.Ending = "O Master termina no inverno do ano 1. Revise máquinas, receitas, peixes e ferramentas. O saldo projetado pelo autor não comprova a conclusão da fazenda.";
    }
}
