using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.VisualLayout;
using Place = Refarmed.Tools.Cheats.DashboardContext.Place;

/// <summary>Reproduz a edição de aparências sem tocar nos dados do usuário ou abrir janelas.</summary>
internal static class VisualProfileChecks
{
    internal static void Run()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Perfis visuais · " + message);
        }

        var initial = VisualProfiles.Default();
        var normal = initial.For(false);
        Check(normal.Toolbar().SequenceEqual(MainTabs), "as nove abas existentes continuam disponíveis");
        foreach (string preset in Presets)
        {
            var layout = FromPreset(preset);
            foreach (string key in Sections)
            {
                var ids = layout.Groups[key].Select(item => item.Id).ToArray();
                Check(ids.Distinct().Count() == ids.Length &&
                    ids.Order().SequenceEqual(normal.Groups[key].Select(item => item.Id).Order()), preset + " · " + key);
            }
            Check(layout.Toolbar().Length is >= 1 and <= 9 && layout.Shows(Panels, Tool), "limites de " + preset);
        }
        Check(MenuColumns(false, 1366, 9) == 3 && MenuColumns(true, 1024, 9) == 9 &&
            MenuColumns(true, 1024 / 1.25, 9) == 3 && MenuColumns(true, 860, 9) == 9 &&
            MenuColumns(true, 859, 9) == 3 && MenuColumns(true, 1024, 1) == 1, "colunas e DPI misto");
        var crowded = normal.Edit(Menu, "Agenda", Change.Toggle);
        Check(crowded.Toolbar().Length == 9 && crowded.Toolbar().Last() == "Mais" && crowded.Shows(Menu, "Ajustes"),
            "excedente do menu continua acessível");
        var simple = FromPreset("Essencial");
        Check(simple.Toolbar().SequenceEqual(["Jornada", "Cheats", "Mais"]), "menu compacto");
        var allHidden = normal;
        foreach (string tab in MainTabs) allHidden = allHidden.Edit(Menu, tab, Change.Toggle);
        Check(allHidden.StartTab == "Mais" && allHidden.Toolbar().SequenceEqual(["Mais"]), "recuperar menu vazio");
        var pinned = simple.Edit(Menu, "Fazenda", Change.Pin).Edit(Menu, "Jornada", Change.Pin);
        Check(pinned.StartTab == "Fazenda" && pinned.Toolbar()[1] == "Jornada", "fixar item oculto");
        var moved = pinned.Edit(Menu, "Jornada", Change.Up).Edit(Menu, "Cheats", Change.Up);
        Check(moved.StartTab == "Jornada" && moved.Toolbar()[1] == "Fazenda", "respeitar os fixados ao mover");
        Check(!moved.Edit(Menu, "Jornada", Change.Toggle).Shows(Menu, "Jornada") && simple.StartTab == "Jornada",
            "ocultar não modifica o modelo original");
        Check(normal.Edit(Panels, Tool, Change.Toggle).Shows(Panels, Tool), "preservar a ferramenta em uso");

        var profiles = initial.WithLayout(false, simple);
        var copied = profiles.CopyFromOther(true).WithLayout(false, moved);
        Check(!copied.For(true).Shows(Menu, "Fazenda") && copied.For(false).Shows(Menu, "Fazenda"),
            "copiar sem criar vínculo");
        var shared = profiles.ToggleSync(false).WithLayout(true, moved);
        Check(shared.For(false).Name == Custom && shared.For(true).Shows(Menu, "Fazenda"), "editar perfil vinculado");
        var separated = shared.ToggleSync(false);
        Check(separated.For(false).Name == Custom && separated.For(true).Name == Complete, "recuperar perfil independente");

        var context = new DashboardContext { Profile = simple };
        ulong frame = 0;
        DashboardContext.Decision Enter(Place place, bool busy = false)
        {
            context.Observe(1, 0, ++frame, place, "Cheats", busy);
            return context.Observe(1, 0, ++frame, place, "Cheats", busy);
        }
        Check(Enter(Place.Waterfall).OpenTab == null && Enter(Place.Winter, true).Suggestion.Length == 0 &&
            context.Accept() == null, "não impor a aba recolhida ao entrar nas minas");
        Check(Enter(Place.Home).OpenTab == "Jornada", "manter automação para ferramentas visíveis");
        context.Profile = normal;
        Check(Enter(Place.Winter).OpenTab == "Mineração", "reabilitar ao restaurar o perfil");

        Check(Enter(Place.Village, true).Suggestion.Length > 0, "sugestão contextual visível");
        context.Profile = simple;
        Check(context.Accept() == null, "trocar o perfil descarta a sugestão anterior");
        var directory = Directory.CreateTempSubdirectory("aurora-layout-");
        var path = Path.Combine(directory.FullName, "visual-profiles.json");
        try
        {
            Check(VisualProfiles.Load(path, out bool error).For(false).Name == Complete && !error,
                "primeira abertura após atualização");
            shared.Save(path);
            var loaded = VisualProfiles.Load(path, out error);
            Check(!error && loaded.Shared != null && loaded.For(true).Toolbar().SequenceEqual(moved.Toolbar()) &&
                loaded.ToggleSync(false).For(true).Name == Complete, "persistir vínculo e organização anterior");
            separated.Save(path);
            Check(VisualProfiles.Load(path, out error).For(false).Groups[Menu][0].Pinned && !error,
                "preservar ordem e fixação depois de reiniciar");
            File.WriteAllText(path, "{");
            Check(VisualProfiles.Load(path, out error).For(false).Name == Complete && error, "arquivo inválido");
            var legacy = VisualProfiles.Default();
            legacy.Integrated.Groups[Menu] = [new("Fazenda"), new("Fazenda"), new("inexistente")];
            legacy.Integrated.Groups[Panels] = [new(Tool, true)];
            legacy.Save(path);
            var clean = VisualProfiles.Load(path, out error).For(false);
            Check(clean.StartTab == "Fazenda" && clean.Shows(Panels, Tool) && clean.Toolbar().Length == 9,
                "ignorar duplicados e recuperar controles obrigatórios");
        }
        finally
        {
            File.Delete(path);
            directory.Delete();
        }
        Console.WriteLine("Verificações de perfis, cópia, sincronização e navegação concluídas.");
    }
}
