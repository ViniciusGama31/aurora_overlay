using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

/// <summary>Controle WPF de consulta ao guia sem depender de conexão com o jogo.</summary>
internal sealed class GuideView : DockPanel
{
    private static readonly CompareInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
    private readonly ComboBox section = new();
    private readonly TextBox search = new() { MinHeight = 30 };
    private readonly ListBox results = new() { MaxHeight = 155, MinHeight = 60 };
    private readonly TextBlock details = DesktopUi.Text("");
    private readonly Button back = new() { Content = "Voltar ao cheat", Visibility = Visibility.Collapsed };
    private Action? returnToCheat;

    /// <summary>Monta a busca do painel clássico e exibe a fonte da ficha selecionada junto ao texto.</summary>
    internal GuideView()
    {
        Margin = new Thickness(6);
        var controls = new StackPanel();
        // Mantenha esta ordem alinhada a GuideSection. Open e Refresh convertem o índice diretamente.
        foreach (string label in new[] { "Estratégias", "Dicas, mitos e falhas", "Presentes por personagem", "Presentes por item" })
            section.Items.Add(label);
        AutomationProperties.SetName(section, "Seção do Guia");
        AutomationProperties.SetName(search, "Buscar no Guia");
        AutomationProperties.SetName(results, "Fichas do Guia");
        foreach (var child in new FrameworkElement[] { back, section, DesktopUi.Text("Buscar no Guia"), search, results })
        {
            child.Margin = new Thickness(0, 2, 0, 4);
            controls.Children.Add(child);
        }
        SetDock(controls, Dock.Top);
        Children.Add(controls);
        var scroll = new ScrollViewer { Content = details, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Children.Add(scroll);
        details.TextWrapping = TextWrapping.Wrap;
        details.SetResourceReference(TextBlock.ForegroundProperty, "PanelText");
        results.DisplayMemberPath = nameof(GuideArticle.Title);
        section.SelectionChanged += (_, _) => Refresh();
        search.TextChanged += (_, _) => Refresh();
        results.SelectionChanged += (_, _) =>
        {
            details.Text = results.SelectedItem is GuideArticle article ? $"{article.Body}\n\nFonte\n{article.Source}" : "";
            scroll.ScrollToTop();
        };
        back.Click += (_, _) => returnToCheat?.Invoke();
        section.SelectedIndex = 0;
    }

    /// <summary>Abre uma seção de referência com a consulta recebida da ficha de origem.</summary>
    internal void Open(GuideSection category, string query = "", Action? returnAction = null)
    {
        // Apenas uma ficha aberta a partir de um comando possui um destino de retorno.
        returnToCheat = returnAction;
        back.Visibility = returnAction is null ? Visibility.Collapsed : Visibility.Visible;
        section.SelectedIndex = (int)category;
        search.Text = query;
        Refresh();
    }

    /// <summary>Transfere o foco para a pesquisa na janela de consulta.</summary>
    internal void FocusSearch()
    {
        search.Focus();
        search.SelectAll();
    }

    /// <summary>Refaz a lista de artigos conforme a seção e o texto pesquisado.</summary>
    private void Refresh()
    {
        if (section.SelectedIndex < 0)
            return;
        var query = search.Text.Trim();
        // A busca compara o título em português e aceita a consulta sem acentos ou maiúsculas.
        results.ItemsSource = GuideCatalog.Articles((GuideSection)section.SelectedIndex)
            .Where(article => query.Length == 0 || Portuguese.IndexOf(article.Title, query,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            .ToArray();
        results.SelectedIndex = results.Items.Count > 0 ? 0 : -1;
        if (results.Items.Count == 0)
            details.Text = "Nenhuma ficha encontrada.";
    }
}
