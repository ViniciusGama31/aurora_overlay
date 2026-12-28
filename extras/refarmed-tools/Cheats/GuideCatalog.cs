namespace Refarmed.Tools.Cheats;

/// <summary>Índices de navegação do guia clássico e do guia integrado.</summary>
internal enum GuideSection
{
    /// <summary>Artigos de planejamento e progresso.</summary>
    Strategies,
    /// <summary>Consultas rápidas sobre mecânicas do jogo.</summary>
    Tips,
    /// <summary>Reações aos presentes agrupadas por personagem.</summary>
    People,
    /// <summary>Busca inversa das reações dos moradores por presente.</summary>
    Items
}

/// <summary>Conteúdo editorial acompanhado de sua origem para consulta posterior.</summary>
internal sealed record GuideArticle(string Title, string Body, string Source)
{
    /// <summary>Usa o título nas listas de navegação e reserva o corpo para a leitura da ficha.</summary>
    public override string ToString() => Title;
}

/// <summary>
/// Fonte local de estratégias, dicas e exemplos de presentes, pesquisável nos dois sentidos da relação.
/// </summary>
internal static class GuideCatalog
{
    private const string Site = "https://harvestmoonbtn.com.br/";
    private static readonly string[] Reactions = ["Ama", "Gosta", "Neutro", "Não gosta", "Odeia"];
    /// <summary>
    /// Associação entre morador, produto e reação usada para construir os dois índices do guia.
    /// </summary>
    private sealed record Gift(string Person, string Item, int Reaction, string Source);
    private static readonly Gift[] Gifts = ReadGifts();
    // As duas direções de busca partem dos mesmos pares. Os índices são montados sob demanda
    // e compartilhados entre consultas para que a ficha e a busca inversa concordem.
    private static readonly Lazy<GuideArticle[]> People = new(() => Gifts.GroupBy(gift => gift.Person)
        .Select(group => new GuideArticle(group.Key, Format(group, gift => gift.Item), group.First().Source))
        .OrderBy(article => article.Title).ToArray());
    private static readonly Lazy<GuideArticle[]> Items = new(() => Gifts
        .GroupBy(gift => gift.Item, StringComparer.OrdinalIgnoreCase)
        .Select(group => new GuideArticle(group.Key, Format(group, gift => gift.Person),
            string.Join("\n", group.Select(gift => gift.Source.Split('#')[0]).Distinct())))
        .OrderBy(article => article.Title).ToArray());

    /// <summary>
    /// Seleciona o conjunto de fichas e só materializa os índices de presentes quando solicitados.
    /// </summary>
    internal static IReadOnlyList<GuideArticle> Articles(GuideSection section) => section switch
    {
        GuideSection.People => People.Value,
        GuideSection.Items => Items.Value,
        GuideSection.Tips => Tips,
        _ => Strategies
    };

    /// <summary>Agrupa os exemplos por reação, removendo repetições antes de exibir a lista.</summary>
    private static string Format(IEnumerable<Gift> gifts, Func<Gift, string> label) =>
        string.Join("\n\n", gifts.GroupBy(gift => gift.Reaction).OrderBy(group => group.Key)
            .Select(group => $"{Reactions[group.Key]}\n{string.Join("\n", group.Select(label).Distinct().Order())}"));

    /// <summary>
    /// Converte a tabela de exemplos em pares de personagem e item, preservando a fonte de cada grupo.
    /// </summary>
    private static Gift[] ReadGifts()
    {
        var gifts = new Dictionary<(string Person, string Item), Gift>();
        var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Cada linha traz personagens, caminho da fonte e cinco listas na ordem de Reactions.
        // Uma coluna vazia deve manter sua posição para não deslocar as avaliações seguintes.
        foreach (string line in GiftExamples.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] columns = line.Split('|');
            foreach (string person in columns[0].Split(';'))
            {
                string source = Site + columns[1];
                sources.Add(person, source);
                for (int reaction = 0; reaction < Reactions.Length; reaction++)
                foreach (string item in columns[reaction + 2].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    gifts.Add((person, item), new(person, item, reaction, source));
            }
        }
        // A matriz compacta complementa os exemplos. Uma classificação explícita substitui o par
        // já cadastrado, enquanto um ponto preserva o exemplo, se houver.
        string[] items = CommonItems.Split(';');
        foreach (string row in CommonGifts.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] columns = row.Split('|');
            string person = columns[0];
            string reactions = columns[1];
            if (reactions.Length != items.Length)
                throw new FormatException($"A lista de presentes de {person} tem tamanho inválido.");
            for (int index = 0; index < items.Length; index++)
            {
                int reaction = reactions[index] - '0';
                if (reaction >= 0 && reaction < Reactions.Length)
                    gifts[(person, items[index])] = new(person, items[index], reaction, sources[person]);
            }
        }
        return gifts.Values.ToArray();
    }

    private static readonly GuideArticle[] Strategies =
    [
        new("Canteiros com regador básico", "Deixe um caminho até as plantas que o regador atual não alcança. Perto da caixa de despacho, reserve os canteiros de acesso mais fácil para as colheitas que pretende vender primeiro.", Site + "estrategias"),
        new("Plantio no fim da estação", "Antes de comprar sementes, compare os dias até o fim da estação com o tempo da primeira colheita. Plante cedo as culturas que rebrotam; escalonar os lotes ajuda a dividir o trabalho de colheita.", Site + "estrategias"),
        new("Renda nos primeiros dias", "Quando ainda há pouca produção, combine a coleta na montanha com visitas à Mina da Cachoeira. O cesto ajuda a transportar mais produtos para despacho quando couber no orçamento.", Site + "estrategias"),
        new("Animais em dias de festival", "Alimente os animais antes de sair para o festival. Mantenha uma reserva de ração para feriados, dias em que a loja fecha e dias de mau tempo.", Site + "estrategias"),
        new("Tarefas dos duendes", "Use os duendes para distribuir a carga de rega, colheita e cuidados com animais. Consulte as condições de contratação e considere as diferenças das opções de contratação introduzidas pelo ReFarmed.", Site + "duendes-os-harvest-sprites"),
        new("Stamina e fontes termais", "Uma pausa nas fontes termais pode ajudar a recuperar energia e reduzir fadiga. Na montanha, planeje a ida às fontes junto da mineração em vez de esperar o personagem desmaiar.", Site + "mecanismos-de-jogabilidade"),
        new("Pesca e peixes lendários", "Comece pelo local e pela estação do peixe desejado. Para os lendários, confira a vara e as condições específicas antes de gastar tempo tentando.", Site + "guia-de-pesca"),
        new("Planejar festivais", "Confira os horários e o local do evento com antecedência. Reserve a parte da manhã para as tarefas que precisam ser concluídas antes do festival.", Site + "festivais"),
        new("Comparar produção antes de plantar", "Compare preço das sementes, tempo de crescimento, preço de venda e colheitas possíveis até o fim da estação. Reserve espaço e stamina para regar e colher a produção.", Site + "guia-de-producao"),
        new("Aniversários e presentes", "Use a data de aniversário para planejar um presente com antecedência. Algumas datas têm alternativa quando coincidem com o aniversário do jogador.", Site + "eventos-anuais"),
        new("Conseguir ingredientes de receitas", "Confira os ingredientes obrigatórios e os opcionais de cada receita. O Ketchup pronto e a Receita de Ketchup são referências distintas.", Site + "receitas"),
        new("Avaliação da fazenda", "Consulte os requisitos do jogo original antes da avaliação do quarto ano. Para interpretar a pontuação no complemento, considere as regras da build do ReFarmed.", Site + "vencendo-o-jogo-requisitos")
    ];

    private static readonly GuideArticle[] Tips =
    [
        new("Mito da água infinita na Mina de Inverno", "O lago não concede carga infinita ao regador. Para comparar o consumo, regue um quadrado de solo cavado e acompanhe a carga.", Site + "rumores-dicas-falsas"),
        new("Power Berries e stamina", "O contador de Power Berries entra na avaliação da fazenda. Editar o contador pelo complemento não reproduz a coleta e não aumenta automaticamente a stamina máxima.", Site + "encontrando-as-power-berries"),
        new("Coração roxo", "Na build validada, 4.999 pontos ainda exibem o coração preto. O roxo começa em 5.000. A afeição romântica tem um campo próprio, distinto da amizade.", Site + "garotas"),
        new("Falhas de casamento", "O guia descreve falhas de casamento específicas de versões e outra ligada a pular o evento. Confira qual caso corresponde à sua edição e às condições da partida.", Site + "falhas-e-explicacoes"),
        new("A bolinha amarela é um rumor", "A bolinha rosa já permite treinar o cachorro. O guia classifica a suposta bolinha amarela que garantiria a vitória como um rumor.", Site + "rumores-dicas-falsas"),
        new("Cão na estufa e tempestades", "O guia classifica como rumor a proteção da estufa por deixar o cão dentro dela. Confira o clima e as opções de proteção da sua versão.", Site + "rumores-dicas-falsas"),
        new("Cesto no Festival da Colheita", "O guia relata a perda do cesto ao usar o recipiente para oferecer um item ao caldeirão. A ocorrência precisa ser confirmada no ReFarmed. A dica conservadora é levar o ingrediente na mão.", Site + "falhas-e-explicacoes"),
        new("Fadiga em chuva ou neve", "A fadiga pode aumentar ao usar ferramentas sob chuva ou neve. Acompanhe seu estado físico mesmo que ainda haja stamina disponível.", Site + "cuidando-de-voce-mesmo")
    ];

    // Cada posição corresponde a um item de CommonItems. 0–4 indicam a reação e ponto indica ausência de classificação única.
    // Ao reordenar os itens, ajuste a mesma coluna em todas as linhas. A verificação de tamanho
    // identifica omissões, mas não identifica uma permutação entre duas colunas.
    private const string CommonItems = "Nabo;Batata;Pepino;Repolho;Morango;Tomate;Milho;Cebola;Abóbora;Abacaxi;Berinjela;Cenoura;Batata-doce;Espinafre;Pimentão;Maçã;Uva silvestre;Broto de bambu;Cogumelo;Trufa;Erva azul;Erva vermelha;Erva verde;Ovo;Ovo das fontes termais;Leite;Queijo;Mel;Farinha;Chocolate;Vinho;Peixe pequeno;Peixe médio;Peixe grande;Cobre;Prata;Ouro;Mystrile;Oricalco;Adamantita;Flor Gota da Lua;Flor Pink Cat";
    private const string CommonGifts = """
Ann|222211222122222112223431011220233144444222
Elli|2222122332222232222212222122213...22222200
Karen|2112221212121113222033311213240...33333411
Mary|2222222212222111100000022111222...22222211
Popuri|3222111231322231222144410130104...44444220
Jeff|2222212222222211102111221121213...33333321
Sasha|2222112211212121222122232131102...33331311
Saibara|121232221322212120103332213233122011111133
Gray|4122222222222232232224213212201...00000022
Doug|22212221212122211000130.2110000...33333333
Doutor|111111111111111220220021012113011022223322
Carter|1111111111111111122233311111030...44444422
Cliff|2212111221212221122233320112311...33333322
Basil|2122221221211121010002020221221...44444411
Anna|2222122221222221122211113131121...11111100
Barley|1212212213111122211124210131233...11111311
May|222321222122223123333421311020422044444400
Thomas|1122122211221222202033311111220...33333322
Lillia|222211122221123102200403211121322033333311
Rick|222222123122322222124441021020021044444422
Duke|221222222112212112213331021221022044444422
Manna|111111211111111111214441211022210044444410
Ellen|121111221221112100003421013002411033333300
Gotz|111222111221121122222420200112120100000022
Kai|322221111122322113334441311102011033344422
Harris|212122132121121121223431021122012233333311
Kano|233312132122122100000002021022022011111111
Louis|221211222112222112122322.220321...44444422
Greg|2222221222222121222244422212421310...22222
Zack|22121122212222211121333122123201103333032.
Stu|333312233133333102344342311020431111111111
Won|2222222222222222222222222222222...22222222
""";

    // Inclui presentes específicos, como pratos cozidos, e as fichas dos duendes.
    private const string GiftExamples = """
Ann|garotas#ann|Ovo das fontes termais;Arroz frito|Morango;Tomate|Nabo;Batata|Galho;Madeira|Pedra;Erva daninha
Elli|garotas#elli|Flor Gota da Lua;Flor Pink Cat|Morango;Leite|Nabo;Batata|Cebola;Abóbora|Pedra;Galho
Karen|garotas#karen|Trufa;Vinho;Batata frita;Pipoca;Sashimi;Pizza|Batata;Pepino|Nabo;Morango|Erva daninha;Maçã|Pedra;Galho
Mary|garotas#mary|Broto de bambu;Cogumelo;Cogumelo venenoso|Abóbora;Espinafre|Nabo;Batata;Vinho|Panqueca vegetariana;Arroz frito|Pedra;Galho
Popuri|garotas#popuri|Flor Pink Cat;Ovo das fontes termais;Mel|Morango;Tomate|Batata;Pepino|Nabo;Abóbora|Pedra;Vinho;Galho
Jeff|aldeoes|Broto de bambu;Bodigizer|Tomate;Pimentão|Nabo;Batata|Mystrile;Oricalco|Pedra;Galho
Sasha|aldeoes|Biscoito;Chocolate|Morango;Tomate|Nabo;Batata|Mystrile;Adamantita|Pedra;Galho
Saibara|aldeoes|Broto de bambu;Trufa|Galho;Madeira|Batata;Repolho|Morango;Abacaxi|Pedra;Erva daninha
Gray|aldeoes|Mystrile;Oricalco;Adamantita|Galho;Madeira|Pepino;Morango|Pimentão;Broto de bambu|Pedra;Nabo
Doug|aldeoes|Broto de bambu;Cogumelo|Repolho;Cebola|Nabo;Batata|Flor Gota da Lua;Flor Pink Cat|Pedra;Galho
Doutor|aldeoes|Flor Magic Red azul;Flor Magic Red vermelha|Nabo;Batata|Flor Gota da Lua;Flor Pink Cat|Pedra;Galho|
Carter|aldeoes|Madeira;Fruta Orange Cup|Nabo;Batata|Galho;Flor Gota da Lua|Erva azul;Erva vermelha|Pedra;Erva daninha
Cliff|aldeoes|Ovo das fontes termais;Panqueca vegetariana|Pepino;Morango|Nabo;Batata|Madeira;Erva azul|Pedra;Galho
Basil|aldeoes|Uva silvestre;Cogumelo|Galho;Batata|Nabo;Pepino|Lã;Novelo|Pedra;Madeira
Anna|aldeoes|Flor Gota da Lua;Flor Pink Cat|Morango;Abacaxi|Nabo;Batata|Ovo das fontes termais;Queijo|Pedra;Galho
Barley|aldeoes|Ovo das fontes termais;Bolinho de arroz|Madeira;Nabo|Batata;Morango|Abacaxi;Adamantita|Pedra;Galho
May|aldeoes|Madeira;Flor Gota da Lua|Tomate;Abacaxi|Nabo;Batata|Repolho;Pimentão|Pedra;Galho
Thomas|aldeoes|Broto de bambu;Trufa;Vinho|Nabo;Batata|Pepino;Repolho|Madeira;Erva azul|Pedra;Galho
Lillia|aldeoes|Flor Magic Red azul;Flor Magic Red vermelha|Morango;Tomate|Nabo;Batata|Pimentão;Mystrile|Pedra;Galho
Rick|aldeoes|Ovo das fontes termais;Mel|Milho;Abacaxi|Nabo;Batata|Madeira;Abóbora|Pedra;Galho
Duke|aldeoes|Ovo das fontes termais;Pão;Vinho|Pepino;Abacaxi|Nabo;Batata|Erva azul;Erva vermelha|Pedra;Galho
Manna|aldeoes|Flor Pink Cat;Mel|Madeira;Nabo|Milho;Flor Magic Red azul|Curry|Pedra;Galho
Ellen|aldeoes|Flor Gota da Lua;Flor Pink Cat|Nabo;Pepino|Batata;Milho|Erva azul;Mystrile|Pedra;Galho
Gotz|aldeoes|Madeira;Mystrile|Nabo;Batata|Morango;Repolho|Feno;Ração de galinha|Pedra;Galho
Kai|aldeoes|Pão;Bodigizer|Tomate;Milho|Batata;Pepino|Nabo;Batata-doce|Pedra;Galho
Zack|aldeoes|Flor Pink Cat;Oricalco|Pepino;Morango|Nabo;Batata|Madeira;Erva azul|Pedra;Galho
Harris|aldeoes|Ovo das fontes termais;Bodigizer XL|Batata;Repolho|Nabo;Pepino|Galho;Madeira|Pedra;Erva daninha
Kano|aldeoes|Broto de bambu;Uva silvestre|Morango;Milho|Nabo;Tomate|Batata;Pepino|Pedra;Galho
Louis|aldeoes|Mel;Pão|Pepino;Morango|Nabo;Batata|Galho;Madeira|Pedra;Erva daninha
Greg|aldeoes|Peixe grande|Milho;Espinafre|Nabo;Batata|Peixe pequeno|Pedra;Galho
Stu|aldeoes|Fruta Orange Cup;Uva silvestre|Galho;Morango|Tomate;Milho|Nabo;Batata|Pedra;Madeira
Won|aldeoes||Peixe|Nabo;Batata|Madeira;Feno|Pedra;Galho
Chef;Nappy;Hoggy;Timid;Aqua;Bold;Staid|duendes-os-harvest-sprites|Farinha;Mel;Vinho|Nabo;Morango|Batata;Pepino|Peixe grande;Peixe médio|Pedra;Galho
""";
}
