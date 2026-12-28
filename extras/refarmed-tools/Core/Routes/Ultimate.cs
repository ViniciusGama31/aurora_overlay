namespace Refarmed.Tools;

// O calendário editorial de Ultimate termina no outono. Tarefas posteriores vêm do
// planejamento adaptativo.
public static partial class JourneyRoutes
{
    // As etapas 281b, 535 e 707 reaproveitam as instruções, preservando os dias de contratação de
    // cada estação.
    private const string Helpers = "Pedir uma semana de colheita aos duendes";
    private const string Flour = "Reserve sete farinhas, uma para cada ajudante. Confira a disponibilidade e solicite a colheita por uma semana. ";

    /// <summary>Organiza as três primeiras estações do roteiro Ultimate. Os pedidos recorrentes aos duendes
    /// compartilham instruções, mas têm conclusões independentes.</summary>
    /// <seealso href="https://harvestmoonbtn.com.br/detonado-ultimate">Roteiro de referência</seealso>
    private static void Ultimate(RouteBook b)
    {
        b.Season(1, 0, Livestock + "Coloque a produção à venda antes das 17h. Colete alimentos, confira a ração e separe duas Moondrops para Karen se passar pela vila. Deixe rega e limpeza para depois das entregas.");
        b.Window("36", 2, 12, "Planejar as pausas da mineração", "Ao atingir 50 de fadiga, o guia recomenda uma hora na fonte. Reduza o trabalho noturno após 22h ou meia-noite com a Mystic Berry. Se insistir até 4h, reserve 4h20–5h20 para recuperar e volte antes das 6h.");
        b.Window("49", 2, 4, "Organizar as incursões sem cesto", "Busque moedas no primeiro andar e saia para recuperar. Partidas de referência às 6h40, 8h, 9h20, 10h40, 12h, 13h20, 14h40 e 16h. Corte rodadas para cumprir os outros prazos. O guia estima 320 G por viagem.", at: 400, until: 960);
        b.Day("211", 2, "Escavar pela primeira fruta", "Faça uma passagem curta, volte para descer na mina e procure a Power Berry. Após mais três passagens, recolha bambu e erva azul por volta das 9h30.", spoiler: true, until: 570);
        b.Day("212a", 2, "Comprar uma galinha e três rações", "Vá à granja, conheça Popuri e alimente a galinha antes de voltar à fonte.", "chickens>=1", at: 660);
        b.Day("212b", 2, "Semear um pepino e três nabos", "Faça mais três incursões e passe na loja a tempo de comprar os pacotes e conhecer Karen. O orçamento do dia é 2.060 G. Regue e corte os galhos restantes.");
        b.Day("212c", 2, "Poupar a árvore da montanha", "Recupere energia antes de subir com o machado. Ao tentar o corte, preserve a árvore para receber a segunda fruta.", spoiler: true);
        b.Day("216a", 3, "Receber o cavalo no rancho", "Faça três incursões, colete e venda os itens silvestres. Visite o rancho por volta das 10h.", "horse>=1", true, at: 600);
        b.Day("216b", 3, "Comprar a escova antes da melhoria", "Após o rancho, recupere-se e volte à mina três vezes. Guarde cobre e treine o machado a 100%. Reserve 1.800 G para a visita à ferraria.", "tool-id:28", until: 930);
        b.Day("217a", 3, "Pedir o machado de cobre", "Entregue o machado e o cobre depois de comprar a escova.", "tool:axe>=1", until: 960);
        b.Window("217b", 3, 5, "Treinar a marreta para a prata", "Use a marreta na mina até passar de 200%. Preserve duas ou três pedras pequenas no terreno.");
        b.Day("222", 4, "Conseguir o cesto por 5.000 G", "Planeje até oito incursões. Passe na loja antes da última recuperação e, se chegar antes das 16h, procure Karen.", "basket>=1");
        b.Window("91", 5, 12, "Organizar as incursões com cesto", "Escolha prata ou melhor. Tente duas incursões por bloco, das 6h40 às 7h40, 9h20 às 10h40, 12h20 às 13h40 e 15h20 às 16h40. Intercale uma hora de fonte. Os 640 G por viagem são uma estimativa.", at: 400, until: 1000);
        b.Day("227", 5, "Comprar a mochila média", "Reserve 3.000 G e ajuste as oito viagens à mina ao horário da loja.", "bag>=1");
        b.Day("232", 6, "Dividir as oferendas de nabo", "Separe até vinte nabos em grupos de cinco. O roteiro procura a Power Berry, uma cena com Karen e um prêmio de 1.000 G. Preserve um nabo no solo.", spoiler: true);
        b.Day("233", 6, "Encomendar a marreta de prata", "Reserve prata e 2.000 G. Retire o machado e entregue a marreta.", "tool:hammer>=2");
        b.Window("234", 6, 11, "Acumular madeira para o galinheiro", "Priorize os troncos fora da fazenda, que voltam a crescer. Corte os da fazenda em seguida até ter 420 unidades.", "lumber>=420");
        b.Day("240a", 7, "Buscar a vara com Greg", "Passe na praia primeiro com espaço livre entre as ferramentas.");
        b.Day("240b", 7, "Treinar o regador até 400%", "Complete as regas antes de usar a energia restante para treinar.");
        b.Window("240c", 7, 14, "Planejar 25.000 G em receitas", "O guia estima essa renda para sustentar a transição da mineração para o plantio. Desconte o tempo dos festivais.");
        b.Day("245a", 8, "Interromper a mina para o festival", "Vá à praça e fale com Karen durante o Festival da Deusa.", at: 810);
        b.Window("245b", 8, 19, "Rever o encontro na cachoeira", "Se Karen perguntar sobre as preocupações do fazendeiro, o roteiro sugere a fazenda ou a vida amorosa.", spoiler: true);
        b.Day("251", 9, "Retirar a marreta de prata", "Passe em Saibara antes das 16h. Depois da madeira, comece a remover as grandes rochas.", "tool:hammer>=2", until: 960);
        b.Day("258", 10, "Encomendar o regador de mystrile", "Antecipe a rega, leve o minério e 5.000 G à ferraria e volte à mina se houver tempo.", "tool:watering-can>=4");
        b.Day("263a", 11, "Ampliar o galinheiro", "Depois da quarta viagem à mina, leve 5.000 G e 420 madeiras a Gotz.", "coopExpanded");
        b.Day("263b", 11, "Levar três pepinos ao lago", "Separe os pepinos da colheita para conseguir a Mystic Berry com Kappa. Venda o restante.", "mystic>=1", true);
        b.Day("268", 13, "Comprar o primeiro lote de sementes", "Retire o regador e planeje 13.580 G para vinte pacotes de repolho, catorze de nabo, cinco de pepino e seis de batata. Se necessário, deixe dez repolhos para amanhã.");
        b.Day("270", 13, "Passar da mina aos canteiros", "Plante os pepinos e as batatas perto do galinheiro. Priorize os cultivos, a rega e a madeira no tempo livre.", at: 1020);
        // Os lotes 275 e 281c têm metas por noite. O planejador distingue cada semeadura pelo sufixo
        // do dia.
        b.Repeat("275", [13,14], "Semear dez repolhos e sete nabos", "Divida os primeiros vinte pacotes de repolho e catorze de nabo em duas noites. Regue cada lote.", at: 1020);
        b.Day("275b", 14, "Guardar 12.000 G para amanhã", "A reserva deve cobrir o novo lote de repolhos e os gastos com os ajudantes.", "money>=12000");
        b.Day("281a", 15, "Comprar vinte pacotes de repolho", "Separe 10.000 G para a segunda leva e aproveite a ida à vila para contratar ajuda.");
        b.Repeat("281b", [15,23], Helpers, Flour + "Deixe pelo menos uma planta madura no campo até conseguir contratar.");
        b.Repeat("281c", [15,16], "Semear a segunda leva de repolho", "Plante dez pacotes por noite e cuide da rega.", at: 1020);
        b.Repeat("284", [16,23], "Repor catorze pacotes de nabo", "Reserve 1.680 G no supermercado para o replantio.", until: 1080);
        b.Repeat("290", [17,18,21,22,25,26], "Ajudar na colheita e replantar nabos", "Confira o lote maduro e a área livre. Preserve uma planta no dia 21 para a próxima contratação.");
        b.Day("295", 18, "Passar na corrida de cavalos", "Divida o dia entre os canteiros e a visita à praça por volta das 14h.", at: 840);
        b.Day("300a", 19, "Comprar a mochila maior", "Passe no supermercado e confira o orçamento de 7.580 G com as sementes.", "bag>=2");
        b.Window("300b", 19, 21, "Reservar batatas e nabos", "Compre mais seis pacotes de batata e catorze de nabo. Guarde para os replantios seguintes.");
        b.Window("305", 20, 30, "Cultivar as flores de Karen", "Se receber as Moondrops, plante e cuide delas até surgir mel. Se a visita atrasar, continue as conversas e os presentes.", spoiler: true);
        b.Day("310", 21, "Solicitar a primeira ampliação da casa", "Reserve 4.700 G e 370 madeiras para Gotz.", "house>=1");
        b.Day("316", 22, "Replantar batatas e ir ao festival", "Use o lote reservado e procure Karen na competição de culinária.");
        b.Day("328", 24, "Levar o machado para mystrile", "Busque o minério se necessário e reserve 5.000 G.", "tool:axe>=4");
        b.Day("346", 27, "Levar a enxada para mystrile", "Passe na ferraria com minério e 5.000 G entre as colheitas.", "tool:hoe>=4");
        b.Repeat("352", [27,28,29,30], "Vender o repolho do lote maduro", "Mire dez canteiros por dia. O guia projeta 22.500 G por safra completa. Confira se as vendas liberaram morango.");
        b.Day("352b", 28, "Encomendar a faca", "Veja a oferta da TV e telefone da hospedaria. Reserve 3.000 G.");
        b.Day("355", 29, "Comprar e alimentar dez vacas", "Antes da colheita, reserve 61.000 G para o gado e o feno. Verifique as vagas disponíveis.", "cows>=10");
        b.Day("360a", 30, "Comprar doze Pink Cats e quarenta abacaxis", "Reserve 47.200 G incluindo a melhoria da foice. O guia antecipa doze flores e dez abacaxis para hoje. Confira se o jogo aceita sementes de verão antes da virada.");
        b.Day("360b", 30, "Encomendar a foice de mystrile", "Limpe os pepinos antes de deixar a ferramenta na ferraria.", "tool:sickle>=4");
        b.Day("361", 30, "Fechar a primavera com 3.600 G", "O balanço publicado projeta 187.460 G de entradas e 183.860 G de gastos. Há divergências nos subtotais. Use o saldo real e cubra faltas com moedas da mina.", "money>=3600");

        b.Season(1, 1, Livestock + Fieldwork + "Priorize as vendas antes das 17h. Confira os utensílios da TV e acompanhe as vendas de verão para liberar abóbora.");
        b.Day("503", 1, "Tentar a fruta da natação", "Depois dos animais e da coleta, vá à praia. A vitória faz parte das metas do roteiro.", spoiler: true);
        // O lote antecipado não entra nessas três metas de dez pacotes por dia.
        b.Repeat("509a", [1,2,3], "Plantar mais dez pacotes de abacaxi", "Complete os quarenta pacotes contando a leva antecipada. Se ela não foi possível, redistribua os que sobraram.");
        b.Day("509b", 2, "Plantar milho, tomate e cebola", "Com 3.600 G compre quatro pacotes de milho, três de tomate e doze de cebola. Na área do futuro pasto plante apenas cebola.");
        b.Window("514", 3, 5, "Separar 2.500 G para a frigideira", "Reforce a renda na mina se as vendas não bastarem.", "money>=2500");
        b.Day("520", 5, "Pedir a frigideira pela TV", "Faça a encomenda de 2.500 G na hospedaria.");
        b.Day("526", 6, "Preparar a disputa de sumô", "O guia marca a vitória para hoje. Confira a data da competição na agenda do jogo e inscreva uma galinha apta.");
        b.Day("532", 7, "Permitir que Anna colha flores", "Verifique a floração das Pink Cats. Se Anna aparecer, deixe-a colher para conseguir a fruta.", spoiler: true);
        b.Repeat("535", [9,20,29], Helpers, Flour + "Organize a ajuda antes das grandes safras e da troca de estação.");
        b.Day("535b", 9, "Colher as cebolas maduras", "Os doze canteiros completos podem render 108 cebolas. Libere a área do pasto depois da colheita.");
        b.Day("541a", 10, "Encomendar a ampliação do celeiro", "O orçamento do guia para obra e ordenhadeira é 8.800 G. Some o custo de madeira se faltar.", "barnExpanded");
        b.Window("541b", 10, 12, "Obter a ordenhadeira", "A compra pode esperar dois dias se a obra consumir a reserva.", "tool-id:26");
        b.Day("546", 18, "Pedir a segunda ampliação da casa", "Reserve 10.000 G mais a madeira que precisar comprar. Use a renda do leite, dos ovos e das plantas.", "house>=2");
        b.Day("552", 19, "Pedir o liquidificador", "Confira a oferta e encomende por 2.500 G.");
        b.Day("563a", 23, "Comprar mais dez vacas", "Use o dinheiro dos abacaxis. Confira a capacidade antes de completar vinte vacas e reserve verba para grama.", "cows>=20");
        b.Day("563b", 23, "Plantar 25 pacotes de grama", "Utilize o terreno das cebolas. O orçamento combinado para vacas e pasto é 72.500 G.");
        b.Day("569", 25, "Contratar a construção da estufa", "O guia prevê 31.050 G para viabilizar a obra com Gotz.", "greenhouse>=1");
        b.Day("575", 26, "Pedir a batedeira", "Reserve 1.000 G e retome a colheita depois do telefonema.");
        b.Day("581", 27, "Completar a marreta de mystrile", "Use o minério reservado e 5.000 G para a última melhoria do roteiro.", "tool:hammer>=4");
        b.Day("590a", 30, "Concluir a venda dos abacaxis", "Priorize o último lote em vez de regar os cultivos externos que não atravessam a estação.");
        b.Day("590b", 30, "Iniciar quatro cultivos na estufa", "Plante um pacote de cada tipo entre abacaxi, milho, abóbora e morango. Verifique os desbloqueios e o custo previsto de 1.950 G.");
        b.Day("658", 30, "Conferir o balanço de verão", "A projeção usa 372.320 G de entradas, 137.950 G em despesas e saldo de 234.370 G. Revise o caixa e as sementes de outono.");

        b.Season(1, 2, Livestock + Fieldwork + "Ajude os duendes antes das 17h. À noite, pesque no lago da montanha para alcançar cinquenta peixes no tanque.");
        // A soma dos lotes de 702 define o limite inicial sugerido pelo editor para o primeiro dia do
        // outono.
        b.Day("702", 1, "Semear os lotes do outono", "Planeje 16.080 G para quarenta pacotes de batata-doce, cinco de berinjela, doze de cenoura e quatro de pimentão. Use a antiga área das flores para a cenoura.");
        b.Repeat("707", [8,17,26], Helpers, Flour + "Confira a coincidência com os lotes de batata-doce.");
        b.Day("713", 10, "Encomendar o forno", "O roteiro chama o utensílio de micro-ondas. Confira a oferta de 5.000 G na TV.");
        b.Day("719", 17, "Pedir os temperos", "Reserve 5.000 G e faça a ligação no caminho dos duendes.");
        b.Day("722", 20, "Plantar espinafre e repor cenouras", "Se o espinafre foi liberado, compre onze pacotes de cada por 5.450 G. O roteiro sugere guardar até 99 unidades de cada cultivo para receitas.");
        b.Day("728", 24, "Encomendar a Power Berry pela TV", "Verifique se a oferta de 5.000 G está disponível após os utensílios.", spoiler: true);
        b.Day("739", 27, "Conferir a entrega da fruta", "Se a compra foi feita no dia 24, confira a entrega antes de marcar a fruta.", spoiler: true);
        b.Day("745", 30, "Obter a vara de pesca aprimorada", "Confira os cinquenta peixes no tanque e a vaga para a ferramenta de Greg.", "tool-id:57", true);
        b.Day("751", 30, "Conferir a meta de 500 mil G", "A estimativa final depende das vendas e da produção real. Confira também o trabalho dos duendes durante as três estações.", "money>=500000");
        b.Day("758", 30, "Planejar o inverno após o desafio", "O roteiro termina aqui. As sugestões seguintes são máquinas de maionese, queijo e novelos, peixes lendários e completar as receitas.", spoiler: true);
    }
}
