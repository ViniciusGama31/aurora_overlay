namespace Refarmed.Tools;

// O índice final do guia Master complementa o texto diário. Em caso de divergência, mantenha
// a data sugerida como observação.
public static partial class JourneyRoutes
{
    /// <summary>Monta o ano do roteiro Master com metas diárias e marcos do índice final. Use o calendário da
    /// partida ao conferir datas de festivais.</summary>
    /// <seealso href="https://harvestmoonbtn.com.br/detonado-master">Roteiro de referência</seealso>
    private static void Master(RouteBook b)
    {
        b.Season(1, 0, Livestock + Fieldwork + "Venda bambu e ervas azuis, junte madeira e minere entre as regas. Se sobrar energia, pesque até as 22h ou até meia-noite após obter a Mystic Berry.");
        b.Day("98a", 2, "Plantar pepino e nabos", "O roteiro dispensa a visita guiada para levantar dinheiro cavando na mina. Alterne a mina com a fonte termal e plante um pacote de pepino e três de nabo.");
        b.Day("98b", 2, "Conseguir a fruta da árvore", "No morro, tente cortar a árvore especial e concorde em poupá-la.", spoiler: true);
        b.Window("98c", 2, 8, "Conhecer as cinco pretendentes", "Aproveite as idas à vila para assistir às apresentações disponíveis antes do festival.", spoiler: true);
        b.Day("103a", 3, "Buscar o cavalo", "Converse com Barley no rancho antes de voltar à mina.", "horse>=1", true);
        b.Day("103b", 3, "Comprar a escova", "Reserve parte da renda para a ferramenta de trato diário.", "tool-id:28");
        b.Day("103c", 3, "Iniciar o galinheiro", "Compre uma galinha e ração para os primeiros dias.", "chickens>=1");
        b.Day("103d", 3, "Procurar a fruta da mina", "Explore a mina da cachoeira. Confira a origem da fruta caso já tenha coletado outras.", spoiler: true);
        b.Window("103e", 3, 14, "Reservar Moondrops para Karen", "A estratégia do guia é oferecer duas flores por dia. Adapte a quantidade ao estoque e às outras amizades.");
        b.Day("108a", 6, "Comprar o cesto", "Passe dos sacos de moedas à venda de prata, ouro e mystrile. Guarde cobre suficiente para o machado.", "basket>=1");
        b.Day("108b", 6, "Oferecer dez nabos à Deusa", "Separe a oferenda da primeira safra e venda o restante.", spoiler: true);
        b.Day("108c", 6, "Encomendar o machado de cobre", "Leve o minério à ferraria antes de concentrar o treino na marreta.", "tool:axe>=1");
        b.Day("108d", 6, "Obter a primeira vara de pesca", "Encontre Greg no cais com uma vaga entre as ferramentas.");
        b.Window("108e", 6, 9, "Treinar a marreta para a prata", "Use a ferramenta na mina até chegar a 200% de experiência.");
        b.Window("108f", 6, 14, "Acompanhar a segunda cena de Karen", "Se o encontro ocorrer, o roteiro sugere responder sobre a fazenda ou a vida amorosa.", spoiler: true);
        b.Day("113", 8, "Ir ao Festival da Deusa", "Termine os cuidados de manhã e converse com os participantes na praça.");
        b.Day("547a", 9, "Comprar a mochila média", "Passe no supermercado para ampliar o espaço de transporte.", "bag>=1");
        b.Day("547b", 9, "Trocar o machado pela marreta na ferraria", "Retire o machado e peça a melhoria da marreta para prata.", "tool:hammer>=2");
        b.Day("119", 11, "Buscar a Mystic Berry", "Leve três pepinos a Kappa no lago e venda o que sobrar.", "mystic>=1", true);
        b.Day("125", 12, "Abrir quinze canteiros", "Retire a marreta, limpe o terreno dos repolhos e preserve algumas pedras.");
        // A regra de plantio consulta master-125b-12, -13 e -14. Uma única janela apagaria as três
        // levas distintas.
        b.Repeat("125b", [12,13,14], "Plantar cinco pacotes de repolho", "Compre o lote do dia com Won. São três levas de cinco para dividir o trabalho no fim da estação.");
        b.Day("128", 14, "Rever as flores de Karen", "No Dia de Ação de Graças, mantenha os presentes habituais se ainda forem úteis.");
        b.Day("134a", 15, "Ampliar o galinheiro", "Depois de garantir os repolhos, confira a madeira e o preço da obra com Gotz.", "coopExpanded");
        b.Day("134b", 15, "Melhorar o machado para mystrile", "Com 400% de experiência, leve o machado e o minério a Saibara.", "tool:axe>=4");
        b.Day("139", 18, "Assistir à corrida de cavalos", "Converse com os moradores antes e depois das provas.");
        b.Day("561", 19, "Plantar as Moondrops recebidas", "Reserve o canteiro para a floração e a futura colmeia.", spoiler: true);
        b.Window("561b", 19, 30, "Mostrar a Louis o primeiro mel", "Quando aparecer a colmeia, separe uma amostra antes de vender.", spoiler: true);
        b.Day("145", 21, "Preparar a ida ao Festival de Culinária", "O guia aponta o dia 21. Confira o calendário da partida antes de seguir à praça.");
        b.Day("561c", 22, "Comprar a mochila maior", "Confira a disponibilidade no supermercado e planeje a visita em torno do festival.", "bag>=2");
        b.Day("151", 26, "Ampliar a casa", "Solicite a primeira ampliação para começar a equipar a cozinha no verão.", "house>=1");
        b.Repeat("157", [27,28,29], "Vender o lote de repolhos do dia", "Confira a maturação dos cinco canteiros correspondentes ao plantio escalonado.");
        b.Day("168a", 29, "Preparar o regador de mystrile", "Após a última rega necessária, entregue o regador à ferraria.", "tool:watering-can>=4");
        b.Day("168b", 29, "Comprar dezesseis pacotes de abacaxi", "Procure Won e guarde os pacotes até o plantio de verão.");
        b.Day("174a", 30, "Preparar 24 canteiros para o verão", "Abra espaço para blocos de 3 × 3. Mantenha passagens para colher os cultivos de produção contínua.");
        b.Day("174b", 30, "Guardar 3.500 G para o verão", "Confira o saldo depois das sementes. As estimativas do guia são 70 mil de receita e 65 mil de gastos na primavera.", "money>=3500");

        b.Season(1, 1, Livestock + Fieldwork + "Guarde ervas vermelhas e flores Pink Cat, leve presentes à vila, confira as ofertas da TV e pesque até meia-noite se sobrar tempo.");
        b.Day("248", 1, "Disputar a natação", "O guia conta com a vitória para receber uma Power Berry. Se perder, registre a fruta como pendente.", spoiler: true);
        // Se mudar a proporção dos cultivos, atualize também a meta master-253a em
        // AgriculturePlanner.Targets.
        b.Day("253a", 2, "Plantar os 24 pacotes do verão", "Retire o regador. Junte quatro pacotes de milho, três de tomate e um de cebola aos dezesseis de abacaxi. Regue tudo.");
        b.Day("253b", 2, "Preparar presentes para Popuri", "Se já tiver flores e o aniversário for amanhã, o guia sugere embrulhar até oito Pink Cats antes de a loja fechar.");
        b.Day("258a", 6, "Preparar a galinha para o sumô", "O texto antecipa a disputa para o dia 6. Verifique o calendário e a inscrição antes de ir à praça.");
        b.Day("258b", 6, "Plantar onze pacotes de Pink Cat", "Complete a renda com a mina. Presenteie Anna com as flores disponíveis e preserve os novos canteiros até a floração.");
        b.Day("263", 12, "Participar do Festival do Tomate", "Converse com os participantes antes e depois da disputa.");
        b.Day("574a", 13, "Receber Anna no jardim", "Com flores suficientes no terreno, deixe Anna colher para tentar obter outra Power Berry.", spoiler: true);
        b.Window("574b", 13, 19, "Completar o lote de cebolas", "O resumo prevê doze pacotes no dia 13. O texto sugere nove ou dez até o dia 19. Ajuste às vendas para liberar abóbora e à área liberada pelas flores.");
        b.Day("269b", 14, "Aumentar o celeiro", "Prepare as vagas do rebanho antes da primeira safra de abacaxi.", "barnExpanded");
        b.Window("269", 20, 21, "Conferir a data do Festival da Vaca", "A narrativa usa o dia 21. Siga o calendário da partida e aproveite o encontro para conversar com a vila.");
        b.Day("274a", 22, "Financiar as dez primeiras vacas", "Venda o primeiro lote de abacaxi e compre apenas o que couber nas vagas e no orçamento.", "cows>=10");
        b.Day("274b", 22, "Semear a primeira metade do pasto", "Plante dez pacotes de grama para cobrir a demanda do rebanho.");
        b.Day("274c", 22, "Encomendar a foice de mystrile", "Leve o minério à ferraria depois do corte de capim.", "tool:sickle>=4");
        b.Day("280", 24, "Assistir aos fogos", "Faça as tarefas cedo e converse com os moradores na praia.");
        b.Window("286a", 27, 28, "Completar as vinte vacas", "O texto inicia a segunda colheita no dia 27 e o índice põe as compras no dia 28. Verifique a capacidade e as vagas para ovelhas antes de investir.", "cows>=20");
        b.Window("286b", 27, 28, "Semear a segunda metade do pasto", "Use a renda dos abacaxis para mais dez pacotes de grama.");
        b.Window("286c", 27, 28, "Pedir a segunda expansão da casa", "Reserve madeira e confirme o orçamento com Gotz.", "house>=2");
        b.Repeat("292", [29,30], "Reforçar o caixa na mina e na pesca", "Cubra os gastos do verão antes de comprar as sementes de outono.");
        b.Day("295a", 30, "Comprar dois pacotes de pimentão", "Passe em Won, limpe o campo e reponha os ingredientes da geladeira.");
        b.Day("295b", 30, "Reservar 8.000 G para o outono", "Compare com a estimativa de 170 mil G de receitas e despesas no verão. Revise também as vendas para liberar abóbora.", "money>=8000");

        b.Season(1, 2, Autumn + " Presenteie as pretendentes, confira a TV e pesque no lago da montanha até meia-noite. Mire dois peixes por dia para o tanque.");
        b.Day("366", 1, "Plantar os 24 pacotes de outono", "Use dezesseis de batata-doce, três de berinjela, três de cenoura e os dois de pimentão guardados.");
        b.Day("372", 3, "Participar do Festival de Música", "Confira o convite e converse com os moradores na igreja.");
        b.Day("378", 7, "Comprar a ordenhadeira", "Consulte Saibara e reserve tempo para ordenhar as vacas adultas.", "tool-id:26");
        b.Day("384", 9, "Separar um ovo para o festival", "Leve o ingrediente à panela comunitária e converse com os participantes.");
        b.Day("390", 12, "Solicitar a estufa", "Verifique os materiais com Gotz e planeje o primeiro cultivo protegido.", "greenhouse>=1");
        b.Day("396a", 13, "Melhorar a enxada ou a marreta", "Escolha a ferramenta pronta para mystrile. A outra fica para o dia 16. A observação da lua é opcional.");
        b.Window("396b", 13, 14, "Comprar oito pacotes de abacaxi", "A narrativa sugere hoje e o resumo indica o dia 14. Guarde as sementes para a estufa.");
        b.Day("401a", 14, "Plantar seis pacotes de cenoura", "Use o espaço das flores e acompanhe as vendas necessárias para liberar espinafre.");
        b.Day("401b", 14, "Aceitar o convite de Duke", "Converse também com Cliff e convide-o para ajudar na colheita.", spoiler: true);
        b.Repeat("406", [15,16,17,18,19,20], "Colher uvas na vinícola", "Se aceitou o trabalho, chegue antes das 17h. Comece pelo canto superior direito antes de Cliff e tente colher as dezesseis uvas.", spoiler: true, at: 1005, until: 1020);
        b.Day("412a", 16, "Concluir a dupla de ferramentas", "Retire a primeira melhoria e encomende a segunda. Confira se tanto a marreta quanto a enxada ficarão em mystrile.");
        b.Day("412b", 16, "Plantar os oito abacaxis na estufa", "Confira o término da obra e aproveite o cultivo protegido.");
        b.Day("415", 21, "Ir ao Festival da Ovelha", "Mesmo sem animal inscrito, converse com os participantes.");
        b.Window("415b", 21, 29, "Povoar o tanque para a nova vara", "Aproxime-se de cinquenta peixes e ultrapasse a marca se necessário. Alimente o tanque.", "fish>=50");
        b.Day("415c", 29, "Receber a vara aprimorada", "Mantenha espaço na mochila ao receber Greg para começar a pesca de inverno.", "tool-id:57", true);
        b.Day("421a", 30, "Revisar a meta social e os cultivos", "Confira o coração azul ou superior das cinco pretendentes e a disponibilidade do espinafre.");
        b.Day("421b", 30, "Reservar dinheiro para o inverno", "Compare o caixa com a projeção de 200 mil G em receitas e 90 mil em despesas. Reserve fundos para a cozinha e as máquinas.");

        b.Season(1, 3, Winter + " Comece o dia testando receitas com os ingredientes disponíveis. Pesque no mar até meia-noite, salvo se estiver buscando uma espécie noturna.");
        FirstWinterMachines(b);
        b.Day("486a", 1, "Buscar as duas frutas do lago", "Confira a parte de trás da mina e escave em seu interior. Repita depois se faltar tempo.", spoiler: true);
        b.Day("486b", 1, "Pescar uma Power Berry no mar", "Separe a busca da fruta das capturas lendárias.", "fishedBerry", true);
        b.Day("486c", 1, "Tentar capturar o Catfish", "Leve a vara ao lago subterrâneo da mina de inverno.", spoiler: true);
        b.Day("486d", 1, "Procurar o Angler à noite", "Reserve a pesca tardia no oceano para a segunda espécie lendária.", spoiler: true);
        b.Day("498", 10, "Disputar a corrida de cães", "Compareça com o cão treinado e converse com os moradores.");
        b.Day("503", 12, "Preparar a pesca do Char", "Complete as quatro receitas de peixe indicadas pelo guia e tente a captura no riacho.", spoiler: true);
        b.Day("508a", 14, "Receber os chocolates de inverno", "O roteiro espera quatro ou mais presentes das pretendentes. Registre o resultado real.", spoiler: true);
        b.Day("508b", 15, "Avaliar o pedido de casamento", "O roteiro sugere a Pena Azul hoje ou no dia 14 até 15h. Confira os eventos pendentes e os objetivos das cinco pretendentes antes de decidir.", spoiler: true);
        b.Window("508c", 14, 30, "Iniciar a venda direta dos peixes", "O roteiro evita o cesto. Use a reserva da geladeira para avançar rumo a mais de duzentos peixes vendidos até meados da próxima primavera.");
        b.Day("514", 24, "Passar a Noite Estrelada com a esposa", "Se já estiver casado, reserve a noite para a celebração em casa.", spoiler: true);
        b.Day("519", 26, "Comprar as sementes do próximo ano", "Planeje o espaço disponível e estoque pacotes extras para evitar compras de última hora.");
        b.Day("525", 30, "Participar da virada no cume", "Converse com os participantes e deixe Saibara por último.", spoiler: true);
        b.Day("530a", 30, "Revisar as conquistas de inverno", "Confira quatro Power Berries na estação, os três peixes lendários, os utensílios, as receitas e as três máquinas.");
        b.Day("530b", 30, "Avaliar a reserva do segundo ano", "A projeção de saldo final é de 200 a 300 mil G. Use o excedente nas pendências. Para outro desafio, o guia sugere tentar o regador de mystrile até o dia 10 da primeira primavera.", "money>=200000");
    }
}
