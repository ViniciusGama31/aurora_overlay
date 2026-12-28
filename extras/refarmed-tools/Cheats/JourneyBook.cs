namespace Refarmed.Tools.Cheats;

/// <summary>
/// Ficha editorial. A data alternativa é avaliada em relação ao aniversário do personagem do jogador.
/// </summary>
/// <remarks>A estação começa em zero e o dia em um. Valores negativos indicam datas sem definição.</remarks>
internal sealed record JourneyPerson(string Name, string Bio, string Routine, int Season, int Birthday, int Alternative, string Source);
/// <summary>
/// Oportunidade no calendário com pré-requisitos e três níveis independentes de revelação de conteúdo.
/// </summary>
internal sealed record JourneyEvent(string Id, string Person, string Title, string Place, string Requirements,
    string Story, string Answers, string Consequences, int Season, int Day, int EndDay,
    int StartMinute, int EndMinute, string Source, int Year = -1, bool Scheduled = false);
/// <summary>Variante concreta de item, reação do destinatário e orientação para obter a unidade.</summary>
internal sealed record JourneyGift(int Id, string Name, int Reaction, string Obtain);

/// <summary>
/// Referências da enciclopédia local. As regras de agenda combinam estes dados com a situação observada no
/// jogo.
/// </summary>
internal static partial class JourneyBook
{
    private const string Site = "https://harvestmoonbtn.com.br/";
    private const string Villagers = Site + "aldeoes", Girls = Site + "garotas",
        Helpers = Site + "duendes-os-harvest-sprites", Family = Site + "casando-se-seu-bebe";
    internal const string BirthdaySource = Site + "eventos-anuais";
    private const string HelperRoutine = "Cabana atrás da igreja. Se já estiver trabalhando, procure na fazenda. A localização individual precisa de confirmação.";

    /// <summary>Traduz o índice de estação do jogo e identifica eventos sem uma estação fixa.</summary>
    internal static string SeasonName(int season) => season switch
    {
        0 => "Primavera", 1 => "Verão", 2 => "Outono", 3 => "Inverno", _ => "Qualquer estação"
    };

    // Os aniversários alternativos só se aplicam quando a data original coincide com a do jogador.
    /// <summary>Lista usada pela enciclopédia e pela rotação de visitas. O nome liga cada ficha às
    /// leituras e aos presentes.</summary>
    internal static IReadOnlyList<JourneyPerson> People { get; } =
    [
        new("Jeff", "Dono do supermercado, marido de Sasha e pai de Karen. Também gosta de pintar.",
            "Atrás do balcão durante o expediente. A residência da família fica separada da loja.", 3, 29, -1, Villagers),
        new("Sasha", "Mãe de Karen e esposa de Jeff. Costuma conversar com as vizinhas.",
            "Procure-a no supermercado e, à tarde, na praça. A residência pode ter acesso restrito.", 0, 30, -1, Villagers),
        new("Karen", "Filha de Jeff e Sasha, amiga de infância de Rick. Gosta de dançar.",
            "Em manhãs secas, procure-a na rua diante do supermercado, por volta das 8h. Ao entrar, ela pode ir para a residência. Confira a loja após as 13h. À noite costuma ir à praia.", 2, 15, 22, Girls),
        new("Saibara", "Ferreiro da vila e avô de Gray. Melhora ferramentas e fabrica acessórios.",
            "Na ferraria na maioria dos dias. Às quintas pode ir à montanha de manhã e ao mercado à tarde.", 0, 11, -1, Villagers),
        new("Gray", "Aprendiz de Saibara, hospeda-se na pousada. Tem interesse em livros.",
            "Ferraria pela manhã e biblioteca no início da tarde. Às quintas também visita a montanha.", 3, 6, -1, Villagers),
        new("Doug", "Pai de Ann. Administra a hospedaria e serve refeições.",
            "Procure o balcão da hospedaria. No dia 5 do outono pode estar na montanha.", 3, 11, -1, Villagers),
        new("Ann", "Filha de Doug. Ajuda a servir os hóspedes e gosta de cozinhar.",
            "Em dias secos costuma visitar as fontes termais antes das 10h. Na hospedaria alterna entre os pisos. Tente o térreo das 13h às 16h ou após as 19h.", 1, 17, 22, Girls),
        new("Doutor", "Médico responsável pela clínica. Trabalha com Elli e vende remédios.",
            "Na clínica, exceto às quartas. Nesse dia procure o lago pela manhã ou a biblioteca à tarde. Se chover, confira a igreja.", 2, 17, -1, Villagers),
        new("Elli", "Enfermeira da clínica, irmã de Stu e neta de Ellen.",
            "Atende na clínica. Às quartas, visite a casa de Ellen antes das 13h ou o mercado no começo da tarde.", 0, 16, 20, Girls),
        new("Carter", "Padre da vila. Cuida da igreja e recebe confissões.",
            "Pela manhã costuma estar diante da igreja. Procure dentro após as 9h ou ao fim da tarde.", 2, 20, -1, Villagers),
        new("Cliff", "Viajante hospedado na vila. Sua rotina muda conforme as oportunidades de trabalho.",
            "Tente a hospedaria cedo e a igreja durante o dia. Depois de uma contratação, verifique a vinícola.", 1, 6, -1, Villagers),
        new("Basil", "Botânico, casado com Anna e pai de Mary.",
            "Casa próxima à biblioteca. Às segundas pode estudar flores na montanha. À noite, tente a hospedaria.", 1, 11, -1, Villagers),
        new("Anna", "Esposa de Basil, mãe de Mary e entusiasta das flores.",
            "Na praça por volta das 14h quando o tempo permite. Às segundas também visita o supermercado.", 2, 22, -1, Villagers),
        new("Mary", "Filha de Anna e Basil. Cuida da biblioteca e escreve nas horas livres.",
            "Biblioteca entre 10h e 16h quando aberta. Na segunda-feira, confira a montanha cedo e o supermercado à tarde.", 3, 20, 25, Girls),
        new("Barley", "Dono do Rancho Yodel, avô de May. Negocia animais e suprimentos.",
            "No rancho ou à entrada pela manhã. Às segundas costuma visitar a casa do prefeito e as fontes termais.", 0, 17, -1, Villagers),
        new("May", "Neta de Barley. Vive no rancho e é amiga de Stu.",
            "Perto do rancho em manhãs secas. Também pode brincar na igreja.", 3, 26, -1, Villagers),
        new("Thomas", "Prefeito de Mineral Town e pai de Harris. Organiza competições e encomendas.",
            "Durante a semana costuma estar em casa. No fim de semana, confira a casa de Ellen ou a praça à tarde.", 1, 25, -1, Villagers),
        new("Lillia", "Administra a granja com os filhos Rick e Popuri.",
            "Na granja. Aos domingos pode visitar a clínica no início da tarde.", 0, 19, -1, Villagers),
        new("Rick", "Criador de galinhas, irmão de Popuri e amigo de Karen.",
            "Em manhãs secas costuma ir até a frente do mercado. Terça é uma boa ocasião para conferir a ferraria à tarde.", 2, 27, -1, Villagers),
        new("Popuri", "Filha de Lillia e irmã de Rick. Mora na granja e cuida das galinhas.",
            "Na maioria das manhãs secas, visite as fontes termais antes das 10h. Aos domingos, igreja e depois praça. Com chuva, tente a granja.", 1, 3, 10, Girls),
        new("Duke", "Responsável pela produção de vinho. É casado com Manna.",
            "Na vinícola pela manhã, muitas vezes no depósito. Procure o exterior à tarde e a hospedaria à noite.", 3, 15, -1, Villagers),
        new("Manna", "Atende na loja da vinícola e é esposa de Duke.",
            "Na vinícola pela manhã e na praça no começo da tarde. Aos sábados pode passar na casa de Anna.", 2, 11, -1, Villagers),
        new("Ellen", "Avó de Elli e Stu. Conhece histórias antigas da montanha.",
            "Em casa, junto à praça. Visite no horário em que a porta estiver aberta.", 3, 13, -1, Villagers),
        new("Gotz", "Carpinteiro que executa as ampliações na fazenda e vende madeira.",
            "Casa e bosque do lenhador. Pela manhã também percorre a montanha. Durante obras, confira sua fazenda.", 2, 2, -1, Villagers),
        new("Kai", "Comerciante que abre o restaurante da praia no verão.",
            "Durante o verão, procure dentro ou diante da loja da praia. Fora da estação, confirme a presença antes de se deslocar.", 1, 22, -1, Villagers),
        new("Zack", "Recolhe os produtos da caixa de vendas. Divide a moradia com Greg.",
            "Tente o mercado cedo ou a fazenda perto das 17h. A casa na praia não admite visitas.", 1, 29, -1, Villagers),
        new("Harris", "Policial, filho de Thomas. Percorre a vila de serviço.",
            "Passa pelo rancho, pela casa de Gotz e pela hospedaria. No fim da tarde volta à casa do prefeito.", 1, 4, -1, Villagers),
        new("Kano", "Fotógrafo hospedado na casa do prefeito. Gosta de animais.",
            "Casa do prefeito durante o dia. À noite procure-o na hospedaria.", 3, 2, -1, Villagers),
        new("Louis", "Pesquisador de insetos. Divide a casa com Gotz e estuda abelhas.",
            "Na casa de Gotz. Aos sábados também visita o campo de flores pela manhã.", 0, 2, -1, Villagers),
        new("Greg", "Pescador que vive com Zack e ajuda a melhorar o equipamento de pesca.",
            "Procure o píer de sexta a domingo, das 7h às 10h ou das 19h às 22h. Sua casa não é acessível.", 0, 29, -1, Villagers),
        new("Stu", "Irmão de Elli e neto de Ellen. É amigo de May.",
            "Dentro ou diante da casa de Ellen. Depois de conhecer May, também pode brincar na igreja.", 2, 5, -1, Villagers),
        new("Won", "Vendedor ambulante de sementes e artigos especiais.",
            "Hospedaria entre 13h e 16h. Às vezes faz ofertas na entrada da fazenda.", 3, 19, -1, Villagers),
        // Os sete duendes têm aniversários próprios, mas compartilham a orientação de localização.
        new("Chef", "Duende de vermelho, responsável pela cozinha do grupo.",
            HelperRoutine, 2, 14, -1, Helpers),
        new("Nappy", "Duende de laranja. Prefere as brincadeiras às tarefas.",
            HelperRoutine, 3, 22, -1, Helpers),
        new("Hoggy", "Duende de amarelo. Gosta de comer e ajudar na fazenda.",
            HelperRoutine, 2, 10, -1, Helpers),
        new("Timid", "Duende de verde. É tímido e se assusta com os animais.",
            HelperRoutine, 1, 16, -1, Helpers),
        new("Aqua", "Duende de azul-claro. Dá atenção especial à aparência.",
            HelperRoutine, 0, 26, -1, Helpers),
        new("Bold", "Duende de roxo. Aceita pedidos de ajuda quando a amizade permite.",
            HelperRoutine, 0, 4, -1, Helpers),
        new("Staid", "Duende de azul-escuro, disposto a colaborar com as tarefas.",
            HelperRoutine, 0, 15, -1, Helpers),
        // A data varia por partida. O planejador só inclui o bebê depois que a leitura confirma o nascimento.
        new("Bebê", "Filho do casal. A data de nascimento define o aniversário. O guia indica que os presentes são aceitos cerca de duas estações depois.",
            "Dentro da casa da fazenda, depois do nascimento.", -1, -1, -1, Family),
    ];
}
