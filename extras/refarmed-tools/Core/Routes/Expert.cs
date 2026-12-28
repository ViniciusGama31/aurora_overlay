namespace Refarmed.Tools;

// Expert acompanha o primeiro ano. A rotina sazonal é diária e as compras por janela têm uma
// única confirmação.
public static partial class JourneyRoutes
{
    /// <summary>Organização diária do roteiro Expert. A primeira semeadura usa a chave 91b para vincular o
    /// lote de repolho ao planejador.</summary>
    /// <seealso href="https://harvestmoonbtn.com.br/detonado-expert">Roteiro de referência</seealso>
    private static void Expert(RouteBook b)
    {
        b.Season(1, 0, Livestock + "Venda a colheita, ervas azuis e bambu. Busque bolsas de moedas na mina, recupere-se no banho, corte madeira e regue.");
        b.Day("91a", 2, "Financiar a primeira plantação", "Dispense o passeio e procure dinheiro na mina até reunir 2.000 G. Recupere energia nas fontes antes de prosseguir.");
        b.Day("91b", 2, "Semear quatro pacotes de repolho", "Compre as sementes com Won, plante e regue antes de dormir.");
        // As metas 96a a 96h podem ocorrer em paralelo. Cada sufixo preserva uma conclusão
        // independente.
        b.Window("96a", 3, 14, "Aumentar a área de repolho", "Some ao menos dez pacotes aos quatro iniciais. O panorama aponta 15 no total até o dia 16.");
        b.Window("96b", 3, 14, "Criar a primeira galinha", "Separe os primeiros ganhos para a granja antes de concluir o plantio.", "chickens>=1");
        b.Window("96c", 3, 15, "Encomendar o machado de cobre", "Treine a ferramenta e separe cobre e dinheiro antes da colheita.", "tool:axe>=1");
        b.Window("96d", 3, 16, "Receber o cavalo", "Passe no rancho para cuidar do potro.", "horse>=1", true);
        b.Window("96e", 3, 16, "Comprar a escova", "Visite a ferraria para cuidar do cavalo.", "tool-id:28");
        b.Window("96f", 3, 16, "Buscar a vara com Greg", "Reserve espaço de ferramenta e procure o pescador na praia.");
        b.Window("96g", 3, 16, "Obter as duas frutas iniciais", "Explore a mina da cachoeira e a árvore da montanha. Aproveite as viagens para recolher madeira.", spoiler: true);
        b.Window("96h", 3, 16, "Plantar um pacote de nabo", "Antecipe se sobrar dinheiro. Reserve cinco unidades para a cachoeira.");
        b.Day("101", 16, "Vender o repolho e plantar pepino", "Venda o lote maduro. Plante um pacote de pepino para o lago e confirme se os nabos foram semeados.");
        b.Day("101a", 17, "Aumentar a mochila", "Use a renda da primeira colheita no supermercado.", "bag>=1");
        b.Window("106a", 16, 22, "Conseguir a terceira Power Berry", "Quando os nabos amadurecerem, leve cinco à cachoeira. Se a semeadura atrasou, priorize a tarefa no dia 22.", spoiler: true);
        b.Window("106b", 16, 22, "Conseguir a marreta de prata", "Treine e encomende a melhoria na ferraria.", "tool:hammer>=2");
        b.Window("106c", 22, 30, "Receber a Mystic Berry", "Assim que houver pepinos maduros, procure Kappa no lago.", "mystic>=1", true);
        b.Day("112", 29, "Solicitar regador de ouro", "Regue cedo antes de entregar a ferramenta a Saibara.", "tool:watering-can>=3");
        b.Day("117", 30, "Garantir o plantio de verão", "Reserve 16.200 G para comprar de Won 16 pacotes de abacaxi e um de Pink Cat. O guia estima 50 mil G na primavera. Invista apenas o excedente na obra do galinheiro ou em sementes.");
        b.Season(1, 1, Livestock + Fieldwork + "Recolha ervas vermelhas, corte troncos e mantenha a renda da mina.");
        b.Day("189", 1, "Disputar a prova na praia", "Tente ganhar a fruta da natação. Se perder, registre a oportunidade futura.", spoiler: true);
        b.Day("195", 2, "Plantar os 16 pacotes de abacaxi", "Use canteiros inteiros de nove espaços. Separe um pacote de Pink Cat para atrair abelhas. Busque o regador e irrigue.");
        b.Day("200", 7, "Disputar o sumô", "Use a primeira galinha para tentar a vitória.");
        b.Day("449", 8, "Solicitar a ampliação do galinheiro", "Use a renda das minas se não antecipou a obra na primavera.", "coopExpanded");
        b.Window("451a", 9, 21, "Obter a mochila maior", "Se o saldo ainda não bastar, aproveite a primeira colheita de abacaxi.", "bag>=2");
        b.Window("451b", 9, 21, "Comprar o cesto", "O cesto ajuda a recolher a grande safra de abacaxi.", "basket>=1");
        b.Window("451c", 9, 21, "Elevar o machado a mystrile", "Assim que houver saldo, leve o machado treinado à ferraria.", "tool:axe>=4");
        // As vendas seguem as duas safras. A expansão e a compra do rebanho têm janelas próprias após
        // a primeira.
        b.Repeat("abacaxi", [22,28], "Vender os abacaxis", "Confira a maturação e envie os frutos no cesto. Priorize melhorias ainda pendentes.");
        b.Window("206a", 22, 23, "Ampliar a casa", "O resumo sugere o dia 22 e o texto usa os lucros no dia seguinte. Libere a cozinha.", "house>=1");
        b.Window("206b", 22, 23, "Estabelecer o primeiro rebanho", "Tente chegar a cinco vacas. Plante um pacote de capim para cada animal.", "cows>=5");
        b.Window("211a", 28, 30, "Expandir o celeiro", "Use a segunda colheita para viabilizar a ampliação.", "barnExpanded");
        b.Window("211b", 28, 30, "Alcançar dez vacas", "Respeite a capacidade disponível e amplie o pasto no mesmo ritmo.", "cows>=10");
        b.Window("150", 23, 30, "Iniciar a compra dos utensílios", "Acompanhe as ofertas de TV quando a cozinha estiver pronta.");
        b.Day("162", 30, "Separar 5.000 G para o outono", "O guia estima 120 mil G no verão. Garanta a verba de batata-doce antes de investir em safras futuras.", "money>=5000");

        b.Season(1, 2, Autumn);
        b.Day("273", 1, "Plantar 16 canteiros de batata-doce", "Compre, plante e regue hoje. Restrinja a saída à coleta de alimentos.");
        b.Repeat("safra", [6,9,12,15,18,21,24,27,30], "Vender a safra de batata-doce", "Confira a maturação. Priorize a casa, depois as ovelhas, a estufa e a reserva de inverno.");
        b.Day("279", 7, "Expandir a casa novamente", "Invista o lucro do primeiro lote com Gotz.", "house>=2");
        b.Day("285", 10, "Criar quatro ovelhas", "Adquira quatro e plante a mesma quantidade de pacotes de capim.", "sheep>=4");
        b.Day("291", 13, "Chegar a oito ovelhas", "Compre o segundo grupo de quatro e amplie o pasto.", "sheep>=8");
        b.Day("297a", 16, "Completar dez ovelhas", "Adquira as duas últimas e plante dois pacotes de capim.", "sheep>=10");
        b.Day("297b", 16, "Elevar a foice a mystrile", "Separe o minério e leve a ferramenta treinada à ferraria.", "tool:sickle>=4");
        b.Window("308a", 21, 22, "Construir a estufa", "O corpo e o panorama usam dias consecutivos. Solicite quando o carpinteiro estiver disponível.", "greenhouse>=1");
        b.Window("308b", 22, 30, "Plantar quatro pacotes de abacaxi na estufa", "Espere a obra ficar pronta. Inclua os canteiros internos na rega diária.");
        b.Window("236", 1, 30, "Continuar equipando a cozinha", "Confira as ofertas de sábado e peça os utensílios que faltam.");
        b.Day("326", 30, "Comprar sementes para o próximo ano", "Só use o que sobrar depois de separar a reserva de inverno.");
        b.Day("246", 30, "Guardar 40.000 G", "O guia estima 150 mil G no outono. Preserve o orçamento das máquinas e ferramentas.", "money>=40000");

        b.Season(1, 3, Winter);
        // As três encomendas do inverno são comuns a outros roteiros e recebem o prefixo de cada
        // livro.
        FirstWinterMachines(b);
        b.Day("382", 1, "Buscar as frutas do inverno", "Procure duas na mina do lago e comece a pescar no oceano para a terceira. Reúna adamantitas durante a escavação.", spoiler: true);
        b.Window("359", 1, 30, "Conferir a quarta fruta e a cozinha", "A estação prevê quatro frutas. Confira o que ainda falta, inclusive nas ofertas de TV, e conclua a compra de utensílios.", spoiler: true);
        b.Repeat("melhoria", [17,21,25], "Entregar uma ferramenta para mystrile", "Escolha uma diferente a cada visita entre marreta, regador e enxada. Ignore a que já estiver no nível máximo.");
        b.Day("417", 30, "Revisar o primeiro ano", "Confira ferramentas, máquinas, obras, lotação e reserva de primavera. A projeção de inverno é de 200 mil G. Receitas e sementes secretas podem continuar no ano seguinte.");
    }
}
