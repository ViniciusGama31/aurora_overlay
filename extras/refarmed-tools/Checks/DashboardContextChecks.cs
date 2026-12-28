using Refarmed.Tools.Cheats;
using Place = Refarmed.Tools.Cheats.DashboardContext.Place;

/// <summary>Casos de navegação automática do painel durante transições, uso manual e mudança de
/// andar.</summary>
internal static class DashboardContextChecks
{
    /// <summary>Simula leituras sucessivas da área e verifica tanto a aba aberta quanto as sugestões
    /// adiadas.</summary>
    internal static void Run()
    {
        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("Dashboard · " + message);
        }

        // Reproduza a palavra de localização do port. A metade baixa identifica o mapa e a alta, a área.
        static Place? Locate(int map, int area, int? floor = null) =>
            DashboardContext.Identify((uint)(map | area << 16), floor);

        Require(Locate(0, 1) == Place.Field && Locate(0, 2) == Place.Home &&
            Locate(0, 4) == Place.Coop && Locate(0, 5) == Place.Barn && Locate(0, 6) == Place.Other,
            "não confundir a estufa com o campo externo");
        Require(Locate(19, 29) == Place.Village && Locate(19, 30) == Place.Village &&
            Locate(47, 49) == Place.Village && Locate(7, 8) == Place.Village,
            "reconhecer os interiores e ruas da vila");
        Require(Locate(19, 1) is null && Locate(0, 0) is null && Locate(255, 29) is null &&
            Locate(0x37, 0x42, 10) is null && Locate(0x43, 68) is null &&
            Locate(0x43, 68, 11) is null, "ignorar pares inválidos e andares não escaváveis");
        Require(Locate(0x43, 68, 1) == Place.Waterfall && Locate(0x37, 56, 10) == Place.Winter,
            "distinguir as duas minas");

        // Uma transição precisa de confirmação em outra leitura. O primeiro quadro pode representar uma área
        // intermediária.
        var context = new DashboardContext();
        ulong frame = 1;
        long restores = 0;
        // Avance o número do quadro em cada leitura simulada. O contador de restaurações pode mudar
        // separadamente.
        DashboardContext.Decision Tick(Place? place, string tab, bool busy = false) =>
            context.Observe(20, restores, ++frame, place, tab, busy);
        DashboardContext.Decision Enter(Place place, string tab, bool busy = false)
        {
            Require(Tick(place, tab, busy).OpenTab is null, "aguardar a segunda leitura de uma transição");
            return Tick(place, tab, busy);
        }

        Require(Tick(Place.Home, "Início").OpenTab is null &&
            context.Observe(20, restores, frame, Place.Home, "Início", false).OpenTab is null &&
            Tick(Place.Home, "Início").OpenTab == "Jornada" && !context.AnimalCare,
            "a mesma imagem do jogo não comprova uma transição");
        Require(Enter(Place.Field, "Jornada").OpenTab == "Fazenda" &&
            Enter(Place.Coop, "Fazenda").OpenTab == "Jornada" && context.AnimalCare &&
            Enter(Place.Barn, "Jornada").OpenTab == "Jornada" && context.AnimalCare &&
            Enter(Place.Village, "Jornada").OpenTab == "Aldeões",
            "oferecer a rotina de animais nos dois locais");
        Require(Enter(Place.Other, "Aldeões").OpenTab == "Início",
            "uma sequência automática conserva a ferramenta original");

        // Entrar e sair de uma mina delimita a visita. Passar para outro andar conserva a ferramenta aberta.
        Require(Enter(Place.Waterfall, "Início").OpenTab == "Mineração",
            "abrir o mapa sem ação de jogo");
        Tick(null, "Mineração");
        Require(Enter(Place.Waterfall, "Mineração").OpenTab is null &&
            Tick(Locate(0x43, 68, 2), "Mineração").OpenTab is null,
            "pausa e troca de andar mantêm a visita");
        Require(Enter(Place.Other, "Mineração").OpenTab == "Início",
            "restaurar a ferramenta se o Aurora abriu o mapa");

        // Se a pessoa estiver usando outra ferramenta, teste a sugestão pendente e seu consumo uma única vez.
        Require(Enter(Place.Winter, "Presentes", true).Suggestion == "Ver mapa" &&
            Tick(Place.Winter, "Presentes", false).OpenTab is null,
            "a busca por presentes não é interrompida");
        Tick(null, "Presentes", true);
        Require(context.Accept() is null, "suspender a sugestão durante a transição");
        Require(Enter(Place.Winter, "Presentes", true).Suggestion == "Ver mapa" &&
            context.Accept() == "Mineração" && context.Accept() is null,
            "aceitar o mapa apenas uma vez");
        context.Manual();
        Require(Tick(Locate(0x37, 56, 3), "Guia").OpenTab is null &&
            Enter(Place.Other, "Guia").OpenTab is null &&
            Enter(Place.Winter, "Guia").OpenTab == "Mineração",
            "respeitar a escolha manual durante a visita e retomar na próxima");
        context.Manual();
        Require(Enter(Place.Other, "Mineração").OpenTab is null,
            "impedir restauração se o jogador escolheu o próprio mapa manualmente");
        Tick(Place.Field, "Início");
        context.Manual();
        Require(Tick(Place.Field, "Guia").OpenTab is null, "preservar escolha durante a transição");

        // A navegação pendente perde a validade ao restaurar a partida ou trocar de processo.
        Enter(Place.Home, "Presentes", true);
        restores++;
        Require(Tick(Place.Home, "Início").OpenTab is null && context.Accept() is null &&
            Tick(Place.Home, "Início").OpenTab == "Jornada",
            "descartar sugestão de estado anterior e exigir nova amostra");
        Require(context.Observe(21, restores, ++frame, Place.Other, "Jornada", false).OpenTab is null &&
            context.Observe(21, restores, ++frame, Place.Other, "Jornada", false).OpenTab is null,
            "não levar retorno automático para outro processo");
    }
}
