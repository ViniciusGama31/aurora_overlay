using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.AuroraDisplays;

/// <summary>Cenários de monitor estendido, espelhamento, reconexão e persistência dos destinos sem depender
/// de telas físicas.</summary>
internal static class DisplayChecks
{
    /// <summary>Simula identificadores e coordenadas de várias telas, incluindo áreas à esquerda e acima da
    /// principal.</summary>
    internal static void Run()
    {
        static AuroraDisplay Screen(string id, int x, int y, int w, int h, bool primary = false)
        {
            var bounds = new Native.Rect { Left = x, Top = y, Right = x + w, Bottom = y + h };
            return new(id, id, bounds, bounds with { Bottom = y + h - 48 }, primary);
        }

        var game = Screen("A", 0, 0, 1366, 768, true);
        var panel = Screen("B", -1024, 0, 1024, 1280);
        var other = Screen("C", 0, -1080, 1920, 1080);
        var pair = new DisplayChoice(true, "A", "B");
        Require(Resolve([], pair, null) == (null, null), "Nenhuma tela");
        Require(Resolve([game], new(), null) == (game, null), "Tela única");
        Require(Resolve([panel, game], new(), null) == (game, panel) &&
            panel.Work.Left == -1024 && panel.Work.Bottom == 1232 && panel.Portrait, "Retrato à esquerda");
        Require(Resolve([panel, game, other], new(), null) == (game, panel), "Terceira tela acima");
        Require(Resolve([game, other], new(), other) == (other, game), "Respeitar o monitor atual do jogo");
        Require(Resolve([game, other], pair, game) == (game, null), "Manter oculto se a tela escolhida sair");
        Require(Resolve([other, panel], pair, other) == (null, null), "Monitor do jogo ausente");
        // A identidade do monitor precisa sobreviver à troca de seu nome de exibição no Windows.
        var moved = panel with { Name = "Tela 3" };
        Require(Resolve([other, moved, game], pair, other) == (game, moved), "Reconectar com outra numeração");
        Require(Resolve([game, panel], pair with { PanelId = "A" }, null) == (game, null), "Destinos coincidentes");
        Require(Resolve([game, game with { Id = "B" }], pair, null) == (game, null), "Telas espelhadas");
        Require(Resolve([game, panel, other with { Id = "b" }], pair, null) == (game, null), "ID repetido");
        Require(Resolve([game, panel, Screen("D", 1366, 0, 1024, 1280)], new(), null) == (game, null),
            "Pedir escolha entre dois retratos");
        Require(Resolve([game, panel with { Work = default }], pair, null) == (game, null),
            "Área útil indisponível durante reconfiguração");
        // As verificações de configuração usam um destino temporário e preservam as preferências do usuário.
        var directory = Directory.CreateTempSubdirectory("refarmed-displays-");
        string file = Path.Combine(directory.FullName, "display.json");
        try
        {
            Require(DisplayChoice.Load(file) == new DisplayChoice(), "Preferência inicial");
            pair.Save(file);
            Require(DisplayChoice.Load(file) == pair, "Persistir o modo e as telas");
            var integrated = pair with { Dual = false };
            integrated.Save(file);
            Require(DisplayChoice.Load(file) == integrated, "Voltar ao integrado sem esquecer os destinos");
            File.WriteAllText(file, "{");
            Require(DisplayChoice.Load(file) == new DisplayChoice(), "Configuração danificada");
        }
        finally
        {
            File.Delete(file);
            directory.Delete();
        }
        Console.WriteLine("Verificações de destinos, desconexão e configuração de telas concluídas.");
    }

    private static void Require(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException($"Falha na verificação de telas: {label}.");
    }
}
