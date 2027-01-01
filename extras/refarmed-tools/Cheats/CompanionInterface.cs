using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Refarmed.Tools.Cheats.IntegratedWindow;

namespace Refarmed.Tools.Cheats;

internal sealed partial class Companion
{
    private string? beforeEditor, appliedArea;
    private static readonly Dictionary<string, string> PlaceNames = new()
    {
        ["Home"] = "Casa", ["Field"] = "Fazenda", ["Coop"] = "Galinheiro", ["Barn"] = "Celeiro",
        ["Village"] = "Vila", ["Waterfall"] = "Mina da Cachoeira", ["Winter"] = "Mina de Inverno", ["Other"] = "Outras áreas"
    };

    private void ApplyScreen()
    {
        if (integrated == null) return;
        dashboardContext.Profile = Layout;
        appliedArea = dashboardContext.Confirmed;
        integrated.ApplyVisualProfile(Layout, appliedArea);
        integrated.ApplyAuroraStyle(Layout.Style);
    }

    /// <summary>Uma mudança de cenário não deve retirar da tela um controle que está sendo usado.</summary>
    private void UpdateLocalBoard(bool busy)
    {
        if (integrated == null || dashboardContext.Confirmed == appliedArea) return;
        if (Mouse.Captured != null || Mouse.LeftButton == MouseButtonState.Pressed ||
            busy && (integrated.MapOpen || pendingLive != null || integratedEntry != null || dashboardManualSearch ||
                IsQuickTab(integratedTab) || integratedTab == EditorTab)) return;
        string? previous = appliedArea;
        appliedArea = dashboardContext.Confirmed;
        if ((previous != null && Layout.Areas.ContainsKey(previous)) ||
            (appliedArea != null && Layout.Areas.ContainsKey(appliedArea)))
            integrated.ApplyBoard(Layout, appliedArea);
    }

    private void PinTool(string name)
    {
        if (integrated == null) return;
        RunIntegrated(() =>
        {
            if (integratedTab == EditorTab && selectedSection != "Interface")
            {
                integrated.SetStatus("Volte à interface para fixar sem perder a edição.");
                return;
            }
            var source = appearanceDraft ?? appearance;
            var screen = appearanceDraft == null ? dual : draftScreen;
            var next = source.WithLayout(screen, source.For(screen).Edit(VisualLayout.Menu, name, VisualLayout.Change.Pin));
            if (appearanceDraft != null)
            {
                appearanceDraft = next;
                if (integratedTab == EditorTab) ShowAppearanceEditor(PrepareIntegratedPage(EditorTab));
                integrated.SetStatus("Alteração no rascunho · Salve em Personalizar.");
                return;
            }
            appearance = next.Persist(LayoutFile);
            appearanceRevision++;
            ApplyScreen();
            integrated.SetStatus(Layout.Groups[VisualLayout.Menu].Any(i => i.Id == name && i.Pinned)
                ? "Fixado na barra · " + name : "Desafixado · " + name);
        });
    }

    /// <summary>Editor compartilhado. Só Salvar e aplicar cruza o limite de persistência do rascunho.</summary>
    private static void DrawAppearanceEditor(StackPanel body, VisualProfiles draft, bool dual,
        string section, bool recovered, Action<VisualProfiles, string> redraw, Action save, Action cancel)
    {
        var layout = draft.For(dual);
        void Go(string next) => redraw(draft, next);
        void Preview(VisualLayout next) => redraw(draft.WithLayout(dual, next), "Interface");
        if (section == "Aparência")
        {
            body.Children.Add(new AuroraStyleEditor(layout.Style, style => Preview(layout with { Style = style }), () => Go("Interface")));
            return;
        }
        if (section.StartsWith("Blocos/", StringComparison.Ordinal))
        {
            string place = section[7..];
            bool general = place.Length == 0;
            var rule = layout.Areas.GetValueOrDefault(place) ?? new AreaLayout(new());
            Note(body, general ? "Painel base" : PlaceNames[place], 20);
            BoardLayout pending = general ? layout.Board : rule.Board;
            void Change(AreaLayout value)
            {
                var areas = new Dictionary<string, AreaLayout>(layout.Areas) { [place] = value with { Board = pending } };
                redraw(draft.WithLayout(dual, layout with { Areas = areas }), section);
            }
            var controls = Row(body, 2);
            Link(controls, "Usar no rascunho", () =>
            {
                if (general) Preview(layout with { Board = pending });
                else Preview(layout with { Areas = new(layout.Areas) { [place] = rule with { Board = pending } } });
            }, true);
            Link(controls, "Voltar", () => Go("Interface"));
            if (!general)
            {
                Note(body, "Ao entrar nesta área");
                var actions = Row(body, 2);
                foreach (var (key, title) in new[] { (AreaReaction.Automatic, "Abrir ferramenta"),
                    (AreaReaction.Suggest, "Só sugerir"), (AreaReaction.LayoutOnly, "Só ajustar blocos"),
                    (AreaReaction.KeepBase, "Manter painel base") })
                    Link(actions, title, () => Change(rule with { Reaction = key }), key == rule.Reaction);
                if (rule.Reaction is AreaReaction.Automatic or AreaReaction.Suggest)
                {
                    var options = Row(body, 3);
                    foreach (string key in new[] { "Padrão" }.Concat(VisualLayout.MainTabs))
                    {
                        string? target = key == "Padrão" ? null : key;
                        Link(options, key, () => Change(rule with { Destination = target }), target == rule.Destination);
                    }
                    if (rule.Destination != null && !layout.Shows(VisualLayout.Menu, rule.Destination))
                        Note(body, "Esta ferramenta está oculta no menu. Ative-a para permitir abertura automática.");
                }
                Link(body, "Remover ajustes deste local", () =>
                {
                    var areas = new Dictionary<string, AreaLayout>(layout.Areas);
                    areas.Remove(place);
                    Preview(layout with { Areas = areas });
                });
            }
            var inherited = general ? BoardLayout.FromVisual(layout) : layout.ResolveBoard(null);
            var editor = new BoardEditor(pending, inherited, changed => pending = changed);
            editor.SetViewport(dual ? 998 : 436, dual ? 1206 : 614);
            body.Children.Add(editor);
            return;
        }
        if (section == "Perfis")
        {
            Link(body, "‹ Interface", () => Go("Interface"));
            DrawLibrary(body, draft, dual, redraw);
            return;
        }
        if (section != "Interface")
        {
            Link(body, "‹ Interface", () => Go("Interface"));
            DrawArrangement(body, draft, dual, section, recovered, redraw, save, cancel);
            return;
        }
        if (recovered) Note(body, "Perfil recuperado. Confira a prévia antes de salvar.");
        var current = draft.Library.FirstOrDefault(p => p.Id == layout.ActiveProfile);
        string screen = draft.Shared != null ? "Telas sincronizadas" : dual ? "Segundo monitor" : "Integrado";
        Note(body, screen + " · " + (current?.Name ?? layout.Name), 18);
        Note(body, layout.Style.Theme + "  ·  " + layout.Navigation + "  ·  " + layout.Areas.Count + " locais personalizados");
        var apply = Row(body, 2);
        Link(apply, "Salvar e aplicar", save, true);
        Link(apply, "Cancelar", cancel);
        Note(body, "Personalizar", 18);
        var sections = Row(body, 2);
        Link(sections, "Aparência", () => Go("Aparência"));
        Link(sections, "Perfis de interface", () => Go("Perfis"));
        Link(sections, "Editar painel base", () => Go("Blocos/"));
        Link(sections, "Menus e seções", () => Go(VisualLayout.Menu));
        Note(body, "Navegação", 17);
        var styles = Row(body, 3);
        foreach (string style in VisualLayout.NavigationModes)
            Link(styles, style, () => Preview(layout with { Navigation = style }), style == layout.Navigation);
        Note(body, "Ajustes por local", 17);
        Note(body, "Cada área herda o painel base. Só as opções que você mudar ficam diferentes.", 13);
        var locations = Row(body, 2);
        foreach (var (id, caption) in PlaceNames)
            Link(locations, caption, () => Go("Blocos/" + id), layout.Areas.ContainsKey(id));
        var sync = Row(body, 2);
        Link(sync, draft.Shared == null ? "Sincronizar telas" : "Separar telas", () => redraw(draft.ToggleSync(dual), section));
        Link(sync, "Copiar da outra tela", () => redraw(draft.CopyFromOther(dual), section)).IsEnabled = draft.Shared == null;
        Link(body, "Restaurar padrão desta organização", () => Preview(VisualLayout.FromPreset(VisualLayout.Complete)));
    }

    private static void DrawLibrary(StackPanel body, VisualProfiles book, bool dual, Action<VisualProfiles, string> redraw)
    {
        var layout = book.For(dual);
        var active = book.Library.FirstOrDefault(p => p.Id == layout.ActiveProfile);
        Note(body, "Perfis de interface", 20);
        Note(body, "O perfil guarda os blocos, os menus e as regras de cada lugar. A partida continua igual.");
        var input = Label("", 17);
        input.TextWrapping = TextWrapping.Wrap;
        string name = "";
        bool theme = active?.Theme ?? false;
        input.Text = "Nome do perfil";
        body.Children.Add(input);
        var keys = Row(body, 9);
        bool lower = false;
        void Type(string text)
        {
            name = text;
            input.Text = name.Length == 0 ? "Nome do perfil" : name;
        }
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZÁÀÂÃÉÊÍÓÔÕÚÇ0123456789-")
            Link(keys, c.ToString(), () => Type(name + (lower ? char.ToLowerInvariant(c) : c)));
        var edit = Row(body, 4);
        Link(edit, "Aa", () =>
        {
            lower = !lower;
            foreach (Button b in keys.Children)
                b.Content = lower ? b.Content.ToString()!.ToLowerInvariant() : b.Content.ToString()!.ToUpperInvariant();
        });
        Link(edit, "Espaço", () => Type(name + " "));
        Link(edit, "⌫", () => Type(name.Length == 0 ? "" : name[..^1]));
        Link(edit, "Limpar", () => Type(""));
        var include = Link(body, "", () => { });
        void Paint() { include.Tag = theme; include.Content = theme ? "✓ Incluir tema" : "○ Incluir tema"; }
        include.Click += (_, _) => { theme = !theme; Paint(); };
        Paint();
        var message = Label("", 14);
        body.Children.Add(message);
        void Try(Func<VisualProfiles> change)
        {
            try { redraw(change(), "Perfis"); }
            catch (InvalidOperationException error) { message.Text = error.Message; }
        }
        var actions = Row(body, 2);
        Link(actions, "Salvar como", () => Try(() => book.Capture(dual, name, theme)), true);
        if (active != null)
        {
            Link(actions, "Atualizar · " + active.Name, () => Try(() => book.UpdateSaved(dual, active.Id, theme)));
            Link(actions, "Renomear", () => Try(() => book.Rename(active.Id, name)));
            Link(actions, "Duplicar", () => Try(() => book.Capture(dual, name, active.Theme, active)));
            var remove = Link(body, "Excluir · " + active.Name, () => { });
            bool confirm = false;
            remove.Click += (_, _) =>
            {
                if (confirm) Try(() => book.Remove(active.Id));
                else { confirm = true; remove.Content = "Confirmar exclusão de " + active.Name; }
            };
        }
        Note(body, "Escolha para pré-visualizar. Volte a Interface para salvar ou cancelar.", 13);
        foreach (var item in book.Library.OrderBy(p => p.Name))
        {
            var option = item.Layout;
            Link(body, $"{item.Name} · {(item.Theme ? option.Style.Theme : "Manter tema")}\n{option.Navigation} · {option.Areas.Count} locais",
                () => Try(() => book.Activate(dual, item.Id)), item.Id == active?.Id);
        }
    }
}
