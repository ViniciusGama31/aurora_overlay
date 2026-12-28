namespace Refarmed.Tools;

// O livro Normal cobre 360 dias. O mesmo índice de metas é preenchido em duas etapas para
// abranger os três anos.
public static partial class JourneyRoutes
{
    /// <summary>Preenche o primeiro ano do roteiro Normal. As chaves dos cultivos também identificam os lotes
    /// no planejamento.</summary>
    /// <seealso href="https://harvestmoonbtn.com.br/detonado-normal">Roteiro de referência</seealso>
    private static void Normal(RouteBook b)
    {
        b.Season(1, 0, Livestock + "Venda a produção madura, brotos de bambu e ervas azuis. Regue as mudas. Limpe o campo aos poucos, preservando uma pedra.");
        b.Day("70", 2, "Conhecer a casa e a vila", "Confira a previsão e o calendário. Pegue enxada, regador e machado. Aceite a visita guiada, treine o assobio com o cão e use o diário só ao encerrar o dia.");
        b.Day("88", 2, "Plantar dois canteiros de pepino", "Compre dois pacotes. Abra um retângulo 3 × 6 com duas passagens centrais para alcançar oito mudas por canteiro. Venda a coleta da montanha antes das 17h e regue.");
        b.Day("93", 3, "Procurar a fruta da montanha", "À tarde, em dia seco, aproxime o machado da árvore isolada e aceite poupá-la. Se chover, volte em outro dia.", spoiler: true);
        b.Window("94", 3, 16, "Explorar a mina da cachoeira", "Procure a Power Berry ao cavar. Passe nas fontes termais quando faltar energia.", spoiler: true);
        b.Window("95", 3, 19, "Treinar a marreta até a prata", "Aproveite a energia restante para praticar em casa ou quebrar pedras. Mire os 200% de experiência do guia.");
        b.Day("97a", 4, "Receber o potro", "Visite o rancho Yodel, aceite cuidar do animal e escolha seu nome.", "horse>=1", true);
        b.Day("97b", 4, "Adquirir a escova", "Compre na ferraria. Escove e chame o potro diariamente. Proteja-o da chuva.", "tool-id:28");
        b.Day("100", 6, "Semear cinco pacotes de nabo", "Separe espaço para cinco canteiros. Regue-os junto com os pepinos.");
        b.Day("669", 6, "Obter a primeira vara", "Procure Greg no cais com espaço de ferramenta livre. Se ele estiver ausente, tente no próximo horário de pesca.", at: 420, until: 600);
        b.Day("104", 7, "Convidar alguém para o festival", "No dia anterior, confirme a disponibilidade da pretendente. A cor do coração pode abranger pontuações diferentes da exigida para o convite.", spoiler: true);
        b.Day("107", 8, "Participar do Festival da Deusa", "Termine o serviço, procure a praça e converse com os moradores antes de falar com Thomas.");
        b.Day("110", 10, "Reservar o lucro dos nabos", "Venda o primeiro lote maduro e preserve o dinheiro para a granja.");
        b.Day("112", 11, "Vender os primeiros pepinos", "Reserve 1.550 G para a granja e ração. Antecipe a compra se o saldo bastar.");
        b.Day("112a", 12, "Começar a criação de galinhas", "Compre a primeira galinha e cinco porções de ração. Incube o primeiro ovo e venda os seguintes enquanto a incubadora estiver ocupada.", "chickens>=1");
        b.Day("113", 12, "Repor nabos e ração", "Use o espaço da primeira colheita para outros cinco pacotes de nabo. Reforce o estoque da granja.");
        b.Day("116", 14, "Conferir o festival de primavera", "Se ainda não tiver cozinha ou biscoitos, use o tempo livre para os cuidados de rotina.");
        // O texto do dia e o índice divergem. Uma janela evita gerar duas encomendas para a mesma ferramenta.
        b.Window("119", 15, 16, "Solicitar machado de cobre", "O resumo aponta o dia 15 e o texto usa a receita dos pepinos do dia 16. Leve cobre, machado treinado e 1.000 G ao Saibara.", "tool:axe>=1");
        b.Day("120", 16, "Atender ao pedido de Thomas", "Se aceitou a encomenda, separe três nabos. Venda a sobra com os pepinos e plante mais cinco pacotes.", spoiler: true);
        b.Window("675", 11, 17, "Comprar a mochila média", "O texto permite antecipar a compra assim que tiver saldo. O índice marca o dia 17. Passe no supermercado uma vez.", "bag>=1");
        b.Day("122", 18, "Assistir à corrida de cavalos", "O potro ainda está crescendo. Converse na praça e economize o dinheiro das apostas.");
        b.Day("123", 19, "Trocar as ferramentas na ferraria", "Retire o machado quando estiver pronto e leve a marreta com prata. Passe a cortar troncos na fazenda e na montanha.", "tool:hammer>=2");
        b.Day("126", 20, "Replantar os nabos", "Venda a colheita e recupere os cinco canteiros, reservando o lucro para o regador.");
        b.Day("128a", 21, "Levar cinco pepinos à cachoeira", "Em tempo seco, ofereça um por vez após o meio-dia para obter a fruta da Deusa.", spoiler: true, at: 720);
        b.Day("128b", 21, "Buscar a Mystic Berry", "Reserve outros três pepinos para Kappa no lago. Venda apenas o excedente.", "mystic>=1", true);
        b.Day("46", 30, "Conferir três Power Berries", "Revise as oportunidades da árvore, da mina e da cachoeira. O contador basta para a quantidade, mas não comprova cada evento.", "berries>=3", true);
        b.Day("132", 24, "Vender os nabos maduros", "Pelo calendário do roteiro, deixe as sementes para quando o supermercado reabrir.");
        b.Day("132b", 25, "Fazer a última semeadura de nabos", "Compre cinco pacotes e regue ainda hoje para colher antes da mudança de estação.");
        b.Day("136", 26, "Encerrar os canteiros de pepino", "Venda a última safra e retire as ramas com a foice.");
        b.Day("140", 29, "Encomendar o regador de ouro", "Regue primeiro. Extraia ouro e leve o regador à ferraria com 3.000 G.", "tool:watering-can>=3");
        b.Day("143", 30, "Comprar as sementes de verão", "Após vender os nabos, procure Won na hospedaria para comprar três pacotes de abacaxi e um de Pink Cat. Guarde até o verão. O guia projeta saldo de 7.000 G.", at: 780);

        b.Season(1, 1, Livestock + Fieldwork + "Venda as ervas vermelhas e corte madeira na montanha. Confira a previsão de tempestade.");
        b.Day("180", 1, "Tentar a vitória na natação", "Vá à praia após a rotina. Alterne impulso e recuperação do fôlego. A Power Berry é opcional.", spoiler: true);
        // A regra normal-183 usa os três lotes de cada hortaliça. A flor é uma recomendação à parte.
        b.Day("183", 2, "Preparar a lavoura de verão", "Use nove canteiros com três pacotes de abacaxi, três de milho e três de tomate. Separe a Pink Cat dos vegetais.");
        b.Day("183w", 2, "Buscar o regador e irrigar", "Retire o regador da ferraria. Reabasteça antes de regar todos os canteiros.", at: 600);
        b.Day("183c", 2, "Pedir a ampliação do galinheiro", "Confira a madeira e o saldo com Gotz. O roteiro prevê a entrega no dia 6.", "coopExpanded");
        b.Day("187", 6, "Usar a segunda incubadora", "Se a obra ficou pronta, distribua os ovos entre as duas incubadoras.");
        b.Day("189", 7, "Disputar o sumô de galinhas", "Inscreva a galinha mais afeiçoada para tentar obter ovos de ouro.", spoiler: true);
        b.Window("190", 8, 30, "Mostrar a Louis o primeiro mel", "Após a floração da Pink Cat, confira a colmeia e procure Louis na casa de Gotz com uma amostra. O guia prevê que o preço de venda passe de 50 para 60 G.", spoiler: true);
        b.Repeat("tomate", [11, 15, 19, 23, 27], "Colher e vender os tomates", "Datas previstas. Confira a maturação e use o cesto se disponível. Economize para as melhorias.");
        b.Day("197", 12, "Escolher uma equipe de tomates", "A competição é opcional. Aproveite o festival se a rotina permitir.");
        b.Repeat("milho", [16, 20, 24, 28], "Recolher o milho", "Confira a maturação real antes de enviar a produção.");
        b.Window("204", 16, 17, "Ampliar a mochila para oito espaços", "O panorama aponta o dia 16. O texto permite usar a renda do milho no dia seguinte.", "bag>=2");
        b.Day("212", 20, "Visitar o Festival da Vaca", "Se ainda não tiver vacas, a visita como espectador é opcional.");
        b.Repeat("abacaxi", [22, 28], "Vender os abacaxis maduros", "Reserve a primeira renda para melhorias e a segunda para a criação de gado.");
        b.Day("215h", 22, "Solicitar a primeira ampliação da casa", "Confira o orçamento com Gotz. A obra libera espaço para cozinha, armário e geladeira.", "house>=1");
        b.Day("215b", 23, "Comprar o cesto", "Use parte da venda dos abacaxis para facilitar as colheitas maiores.", "basket>=1");
        b.Day("215a", 23, "Melhorar o machado para mystrile", "Leve a ferramenta treinada e o minério à ferraria.", "tool:axe>=4");
        b.Day("222", 24, "Assistir aos fogos na praia", "À noite, convide uma pretendente se houver oportunidade.", spoiler: true);
        b.Day("226", 26, "Encomendar a faca pela TV", "Com a cozinha pronta, confira o programa e faça o pedido por telefone. Planeje 3.000 G.");
        b.Day("231", 29, "Comprar a primeira vaca", "Adquira forragem e reserve espaço para os vegetais que serão guardados.", "cows>=1");
        b.Day("234", 30, "Liberar o terreno", "Retire as plantas de verão com a foice e prepare a área do outono. A previsão do guia é de 40 mil G em receitas e 35 mil em gastos.");

        b.Season(1, 2, Autumn + "Treine a busca da bola com o cão uma vez por dia.");
        b.Day("268", 1, "Plantar nove canteiros de batata-doce", "Prepare e regue os nove pacotes. Reserve 100 G para a bola quando Won aparecer.");
        b.Day("272a", 2, "Verificar o convite do pastor", "Se Carter pedir ajuda, aceite para participar da apresentação.", spoiler: true);
        b.Day("272", 3, "Participar do festival de música", "Procure Carter na igreja no início da noite.", at: 1080, until: 1140);
        b.Repeat("batata", [6,9,12,15,18,21,24,27,30], "Recolher as batatas-doces", "Venda a safra que estiver pronta. Na última colheita, reserve algumas para a cozinha.");
        b.Day("276", 7, "Comprar a ordenhadeira", "Passe na ferraria com a renda da primeira colheita.", "tool-id:26");
        b.Day("279", 9, "Contribuir para o festival da colheita", "Reserve um ovo para a panela coletiva da praça.");
        b.Day("279a", 10, "Encomendar a panela", "Confira a oferta da TV e faça o pedido na hospedaria.");
        b.Day("282", 12, "Ampliar o celeiro", "Procure Gotz para encomendar a ampliação.", "barnExpanded");
        b.Day("282b", 12, "Formar o pasto", "Plante 12 pacotes de grama na borda do terreno. Não é preciso regar a grama.");
        b.Day("285", 13, "Acompanhar a lua cheia", "O detonado sugere subir antes das 20h. Confira a janela real no calendário da partida.", spoiler: true, at: 1080, until: 1200);
        b.Day("288", 14, "Organizar a vindima", "Se aceitar a oferta de Duke, fale com Cliff ainda hoje para que possa participar e permanecer na vila.", spoiler: true);
        b.Repeat("290", [15,16,17,18,19,20], "Ajudar na colheita da vinícola", "Se aceitou o trabalho, saia às 16h30 e chegue entre 16h45 e 16h59 a cada dia. Comece no alto à direita antes que Cliff bloqueie uma das 16 uvas.", spoiler: true, at: 1005, until: 1020);
        b.Window("713a", 16, 17, "Pedir o liquidificador", "O texto sugere o dia 16, o índice indica o dia 17. Confira o programa de sábado antes de telefonar da hospedaria.");
        b.Day("314", 21, "Verificar o Festival da Ovelha", "Só conte com participação se já tiver uma ovelha apta.");
        b.Day("318", 24, "Pedir a batedeira", "Consulte o TV Shopping antes de gastar a renda na criação.");
        b.Repeat("duas-vacas", [13,20,25], "Comprar até duas vacas", "Consulte o rancho, as vagas e a forragem. Pare assim que atingir dez vacas.");
        b.Repeat("uma-vaca", [16,22,28], "Comprar mais uma vaca", "Complete o rebanho somente se estiver abaixo da meta de dez vacas.");
        b.Day("321", 30, "Conferir o rebanho bovino", "O resumo lista mais compras que as necessárias se a vaca do verão já está no celeiro. Use a contagem atual e confira o saldo previsto de 10 mil G.", "cows>=10");

        b.Season(1, 3, Winter + "Se sobrar tempo, pesque no mar.");
        b.Window("342", 1, 30, "Conseguir foice de mystrile", "Aproveite o período sem lavoura externa para levá-la ao ferreiro.", "tool:sickle>=4");
        b.Window("344", 1, 30, "Adquirir tesoura", "Compre na ferraria para iniciar a tosquia.", "tool-id:27");
        b.Window("345", 1, 30, "Criar cinco ovelhas", "Compre conforme houver dinheiro e forragem. Tente ter a primeira até o dia 8.", "sheep>=5");
        b.Day("358", 1, "Explorar o lago congelado", "Procure uma fruta atrás da mina e outra nas escavações. Encha o cesto com trinta peças entre oricalco e adamantita e reserve amostras para a próxima estação.", spoiler: true);
        b.Window("359", 1, 30, "Procurar a fruta do oceano", "Pesque na praia durante o inverno. Com as duas da mina e a oferta da TV, são quatro oportunidades.", "fishedBerry", true);
        b.Day("359a", 1, "Pedir o rolo de massa", "Confira a oferta de sábado no TV Shopping.");
        b.Window("362", 7, 8, "Comprar o forno", "O índice aponta o dia 7 e o texto o dia 8. Confirme o programa de sábado antes de telefonar.");
        b.Day("365", 10, "Participar da corrida de cães", "Leve o cão treinado se quiser disputar a prova.");
        b.Day("367", 14, "Receber visitas de inverno", "Se ainda estiver solteiro, verifique a chegada de presentes. O roteiro sugere alcançar 10 mil pontos com cada jovem até hoje. A pontuação sozinha não confirma a visita.", spoiler: true);
        b.Day("368", 15, "Encomendar os temperos", "Confira o programa e telefone para o TV Shopping.");
        b.Day("371", 22, "Pedir a Power Berry da TV", "Confira a oferta da semana e reserve o dinheiro antes de telefonar.", spoiler: true);
        b.Day("375a", 23, "Conferir o convite para jantar", "Visite as pretendentes e confirme se recebeu um convite para amanhã.", spoiler: true);
        b.Day("375", 24, "Comparecer ao jantar", "Se convidado, vá à casa indicada para a Noite Estrelada.", spoiler: true, at: 1080, until: 1200);
        b.Day("379", 29, "Pedir a frigideira", "Confira a oferta no canal de compras.");
        b.Day("382", 30, "Assistir à virada na montanha", "Depois das tarefas, suba ao cume para a celebração à meia-noite.");
        NormalLaterYears(b);
    }

    /// <summary>Completa a cobertura de três anos sem duplicar as etapas de introdução da fazenda.</summary>
    private static void NormalLaterYears(RouteBook b)
    {
        const string routine = Livestock + Fieldwork + "Guarde a coleta da montanha para cozinhar.";
        b.Season(2, 0, routine + " Quando o cavalo crescer, monte nele diariamente.");
        b.Day("418", 1, "Celebrar o Ano Novo", "Escolha entre a praça e a hospedaria depois do trabalho.");
        b.Window("419a", 1, 30, "Completar as dez ovelhas", "A introdução fala em mais seis e o resumo em cinco. Compre apenas até completar dez para deixar espaço para as vacas.", "sheep>=10");
        b.Window("419e", 1, 30, "Completar as dez vacas", "Verifique o total depois das compras do primeiro ano.", "cows>=10");
        b.Window("419b", 1, 30, "Ampliar o pasto", "Depois da compra dos animais, plante nove pacotes de grama.");
        b.Window("419c", 1, 30, "Fazer a segunda expansão da casa", "Use a renda disponível depois de garantir o pasto e consulte Gotz.", "house>=2");
        b.Window("419d", 1, 30, "Conseguir a máquina de maionese", "Com a obra e o galinheiro prontos, leve adamantita à ferraria.");
        b.Window("420", 1, 18, "Preparar o cavalo adulto", "Mantenha pelo menos oito corações e cavalgue diariamente assim que ele crescer.");
        b.Day("423", 2, "Plantar seis canteiros de repolho", "Procure Won para as sementes, já que o supermercado fecha neste dia.");
        // O plano de hoje inclui só quatro pacotes de batata. A etapa 434 cobre os dois replantios.
        b.Day("427", 3, "Diversificar o plantio de primavera", "Planeje três pacotes de pepino, um de nabo e doze de batata. Plante quatro de batata por vez e guarde nabos na geladeira.");
        b.Day("430", 8, "Ir ao Festival da Deusa", "Se quiser companhia, faça o convite na véspera.");
        b.Window("434", 11, 29, "Fazer duas reposições de batata", "Venda cada lote maduro e replante quatro pacotes até completar os doze. Confira se o morango foi liberado.");
        b.Day("437", 14, "Distribuir biscoitos de primavera", "Use a cozinha e ofereça os biscoitos antes de 17h.", until: 1020);
        b.Day("440", 18, "Disputar a corrida", "Se o cavalo estiver apto, tente a premiação da Power Berry. A prova volta no ano seguinte.", spoiler: true);
        b.Window("444a", 1, 21, "Conseguir as folhas de chá", "Planeje a visita aos duendes antes da competição.", spoiler: true);
        b.Day("444", 22, "Preparar chá para a competição", "Leve o chá relaxante ao festival de culinária.");
        b.Day("447", 30, "Separar sementes para as próximas estações", "Reserve ingredientes e sementes de morango. Em Won, garanta ao menos quatro abacaxis e Pink Cat para o verão. O texto usa 12 flores e o resumo, 11.");
        b.Season(2, 1, routine);
        b.Window("463", 1, 30, "Comprar as máquinas restantes", "Procure Saibara com adamantita para as máquinas de queijo e novelo quando o saldo permitir.");
        b.Window("466", 1, 30, "Construir a estufa", "Separe madeira e dinheiro para contratar Gotz.", "greenhouse>=1");
        b.Day("483", 1, "Repetir a prova de natação", "Tente a fruta se ainda não a recebeu no ano anterior.", spoiler: true);
        b.Day("488", 2, "Cultivar para liberar abóboras", "Plante abacaxis, um milho, um tomate se necessário, quatro cebolas e doze pacotes de flores na extremidade do terreno. Compre doze pacotes de cebola e replante com os oito de reserva.");
        b.Day("491", 7, "Disputar novo sumô", "Priorize uma boa galinha que ainda não tenha ganhado a competição.");
        b.Day("495", 12, "Participar da festa do tomate", "A disputa é opcional.");
        b.Day("498", 20, "Disputar o Festival da Vaca", "Se inscreveu a vaca mais antiga na véspera, compareça ao julgamento.");
        b.Day("502", 24, "Ver os fogos", "À noite, procure companhia na praia se desejar.");
        b.Day("506", 30, "Conferir a abóbora", "Veja se as vendas liberaram sementes de abóbora para o próximo verão.");
        b.Season(2, 2, routine);
        b.Window("532", 1, 30, "Liberar e cultivar espinafre", "Planeje quatro canteiros de berinjela, seis de cenoura com replantio e dois de pimentão. Reserve dias para o espinafre.");
        b.Window("521", 1, 30, "Adiantar o livro de receitas", "Cozinhe pratos diferentes com a reserva de ingredientes.");
        b.Season(2, 3, Livestock + "Corte troncos se necessário.");
        b.Season(3, 0, routine);
        b.Window("568", 1, 30, "Cultivar morangos", "Se necessário, complete as vendas para desbloquear as sementes e plante a tempo da colheita.");
        b.Window("569", 1, 30, "Revisar receitas de primavera", "Priorize os pratos ainda ausentes do livro.");
        b.Day("580", 18, "Rever o prêmio da corrida", "Se a fruta ainda estiver pendente, confira as medalhas e a troca de prêmios.", spoiler: true);
        b.Season(3, 1, routine);
        b.Window("594", 1, 30, "Cultivar abóboras", "Use as sementes liberadas no verão anterior.");
        b.Window("595", 1, 30, "Concluir o livro de receitas", "Confira o registro dos pratos, inclusive os que dependem de ingredientes guardados.", "recipes>=64");
        // Nas duas últimas estações o guia mantém apenas as rotinas. Sugestões adicionais pertencem à Jornada.
        b.Season(3, 2, routine);
        b.Season(3, 3, Livestock + "Corte troncos conforme a necessidade. No próximo ano virá a avaliação da fazenda.");
    }
}
