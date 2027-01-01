using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using Place = Refarmed.Tools.Cheats.DashboardContext.Place;

/// <summary>Usa duas gerações de preferências descartáveis. Não depende dos arquivos da máquina.</summary>
internal static class InterfaceProfileChecks
{
    internal static void Run()
    {
        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException("Interface · " + reason);
        }
        static void Reject(Action action, string reason)
        {
            try { action(); }
            catch (InvalidOperationException) { return; }
            throw new InvalidOperationException("Aceitou " + reason);
        }
        var directory = Directory.CreateTempSubdirectory("aurora-interface-");
        var old = Path.Combine(directory.FullName, "visual-profiles.json");
        var path = Path.Combine(directory.FullName, "interface-v2.json");
        try
        {
            var a = VisualLayout.FromPreset("Detonado");
            var b = VisualLayout.FromPreset("Fazendeiro");
            var c = VisualLayout.FromPreset("Relacionamentos");
            // A versão anterior não tinha grupos de abas, temas ou perfis com identificador.
            object Legacy(VisualLayout layout) => new { layout.Name, Groups = layout.Groups.ToDictionary(pair => pair.Key,
                pair => pair.Key == VisualLayout.Menu ? pair.Value.Take(18).ToArray() : pair.Value) };
            File.WriteAllText(old, System.Text.Json.JsonSerializer.Serialize(new { Version = 1,
                Integrated = Legacy(a), Dashboard = Legacy(b), Shared = Legacy(c) }));
            string original = File.ReadAllText(old);
            var migrated = VisualProfiles.ReadInterface(path, old, out bool error);
            Require(!error && migrated.Shared?.Name == c.Name && migrated.Version == 2, "migração");
            foreach (bool dual in new[] { false, true })
            {
                var separate = migrated.ToggleSync(dual);
                Require(separate.For(dual).Name == c.Name && separate.For(!dual).Name == (dual ? a.Name : b.Name),
                    "recuperação dos modos independentes");
            }
            var initial = migrated.Persist(path);
            var loaded = VisualProfiles.ReadInterface(path, old, out error);
            Require(!error && loaded.Library.Length == 0 && loaded.Shared!.Name == c.Name &&
                File.ReadAllText(old) == original, "migração idempotente");
            var style = new AuroraStyle { Theme = AuroraStyle.Wood };
            var book = loaded.WithLayout(false, c with { Style = style }).Capture(false, "Mineração", true);
            var first = book.Library.Single().Id;
            book = book.Capture(true, "Inverno", false, book.Library[0]);
            var winter = book.Library[1].Id;
            book = book.WithLayout(true, c with { Style = new() { Theme = AuroraStyle.Focus } }).Activate(true, winter);
            Require(book.For(true).Style.Theme == AuroraStyle.Focus && book.Activate(true, first).For(true).Style == style,
                "troca com e sem tema");
            Reject(() => book.Capture(false, " MINERAÇÃO ", false), "nome duplicado");
            Reject(() => book.Rename(first, " "), "nome vazio");
            book = book.Rename(first, "Cachoeira");
            for (int n = 2; n < 100; n++) book = book.Capture(false, "Perfil " + n, false);
            var active = book.For(true).ActiveProfile!.Value;
            book = book.Persist(path);
            var read = VisualProfiles.ReadInterface(path, old, out error);
            Require(!error && read.Library.Length == 100 && read.For(false).ActiveProfile == active &&
                read.Remove(active).For(true).ActiveProfile == null, "100 perfis e exclusão do ativo");
            Reject(() => initial.Persist(path), "gravação concorrente");
            book.Remove(active).Persist(path);
            File.WriteAllText(path + ".tmp", "interrompido");
            File.WriteAllText(path, "{");
            var recovered = VisualProfiles.ReadInterface(path, old, out error);
            Require(error && recovered.Library.Length == 100, "recuperar cópia após truncamento");
            recovered.Persist(path);
            const string future = "{\"Version\":8}";
            File.WriteAllText(path, future);
            var unknown = VisualProfiles.ReadInterface(path, old, out error);
            Reject(() => unknown.Persist(path), "gravação sobre formato futuro");
            Require(error && File.ReadAllText(path) == future && File.ReadAllText(old) == original, "arquivos protegidos");
        }
        finally { directory.Delete(true); }

        var layout = VisualLayout.FromPreset(VisualLayout.Complete) with
        {
            Board = new BoardLayout().Set(BoardLayout.Mine, new BoardBlock { X = 240, Width = 320 }),
            Areas = new()
            {
                ["Waterfall"] = new(new BoardLayout().Set(BoardLayout.Mine, new BoardBlock { Width = 450, Hidden = false }), AreaReaction.LayoutOnly),
                ["Winter"] = new(new(), AreaReaction.Suggest, "Aldeões"),
                ["Home"] = new(new(), AreaReaction.Automatic, "Fazenda")
            }
        };
        Require(layout.ResolveBoard("Waterfall").Get(BoardLayout.Mine) is { X: 240, Width: 450, Hidden: false }
            && layout.ResolveBoard("Winter").Get(BoardLayout.Mine).Width == 320, "exceção local");
        var ctx = new DashboardContext { Profile = layout };
        ulong frame = 0;
        DashboardContext.Decision Enter(Place p)
        {
            ctx.Observe(1, 0, ++frame, p, "Início", false);
            return ctx.Observe(1, 0, ++frame, p, "Início", false);
        }
        Require(Enter(Place.Waterfall).OpenTab == null && ctx.Confirmed == "Waterfall", "ajustar somente painel");
        Require(Enter(Place.Winter).Suggestion == "Ver Aldeões" && ctx.Accept() == "Aldeões", "sugestão local");
        Require(Enter(Place.Home).OpenTab == "Fazenda" && Enter(Place.Home).OpenTab == null, "uma abertura por área");
        Console.WriteLine("Interface · migração, perfis, concorrência, recuperação e locais verificados.");
    }
}
