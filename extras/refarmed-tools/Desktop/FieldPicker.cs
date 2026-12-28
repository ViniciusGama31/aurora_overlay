using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Refarmed.Tools.Desktop;

/// <summary>Controle de edição orientado pelo catálogo. O hospedeiro fornece a origem dos valores e a
/// operação de confirmação.</summary>
public sealed class FieldPicker : Grid
{
    private readonly ComboBox categories = new() { MinWidth = 160, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBox search = new() { MinWidth = 100 };
    private readonly ListBox results = new() { MinHeight = 90 };
    private readonly TextBlock current = DesktopUi.Text("");
    private readonly TextBox number = new() { MinWidth = 80, MaxLength = 10, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly ComboBox options = new() { MinWidth = 145 };
    private readonly Button apply;
    private IReadOnlyList<Field> fields = [];
    private Func<Field, uint?>? read;
    private Action<Field, uint>? update;
    private Action<Exception>? error;

    /// <summary>Constrói os filtros, a lista de resultados e os dois editores alternativos de número ou
    /// opção.</summary>
    public FieldPicker()
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(categories, Dock.Left);
        filters.Children.Add(categories);
        filters.Children.Add(search);
        System.Windows.Automation.AutomationProperties.SetName(categories, "Categoria");
        System.Windows.Automation.AutomationProperties.SetName(search, "Buscar cheats");
        search.ToolTip = "Buscar pelo nome";
        filters.LastChildFill = true;
        Children.Add(filters);
        SetRow(results, 1);
        Children.Add(results);
        var editor = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        editor.Children.Add(current);
        var row = new WrapPanel();
        number.Margin = options.Margin = new Thickness(0, 4, 8, 4);
        System.Windows.Automation.AutomationProperties.SetName(number, "Novo valor");
        System.Windows.Automation.AutomationProperties.SetName(options, "Novo valor");
        row.Children.Add(number);
        row.Children.Add(options);
        apply = DesktopUi.Button("Aplicar", Apply);
        row.Children.Add(apply);
        editor.Children.Add(row);
        SetRow(editor, 2);
        Children.Add(editor);
        categories.SelectionChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        results.SelectionChanged += (_, _) => Refresh();
    }

    /// <summary>Substitui a fonte de campos e as operações de leitura, edição e tratamento de falhas para o
    /// diário atual.</summary>
    public void Bind(IEnumerable<Field> values, Func<Field, uint?> reader, Action<Field, uint> setter, Action<Exception> onError)
    {
        fields = values.ToArray();
        read = reader;
        update = setter;
        error = onError;
        // Ao trocar de diário, a lista de categorias pode mudar. Preserve a anterior apenas se ainda existir.
        var selected = categories.SelectedItem as string;
        categories.ItemsSource = fields.Select(f => f.Category).Distinct().Prepend("Todas as categorias").ToArray();
        categories.SelectedItem = selected;
        if (categories.SelectedIndex < 0)
            categories.SelectedIndex = 0;
        Filter();
    }

    /// <summary>Preserva a seleção quando o campo ainda pertence ao resultado da categoria e da
    /// busca.</summary>
    private void Filter()
    {
        var selected = results.SelectedItem;
        var compare = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
        // A busca aceita, por exemplo, "coracao" para uma ficha com "coração".
        const CompareOptions rules = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        results.ItemsSource = fields.Where(field =>
            (categories.SelectedIndex <= 0 || (string?)categories.SelectedItem == field.Category) &&
            compare.IndexOf(field.Name, search.Text.Trim(), rules) >= 0).ToArray();
        results.SelectedItem = selected;
        if (results.SelectedIndex < 0 && results.Items.Count > 0)
            results.SelectedIndex = 0;
        Refresh();
    }

    /// <summary>Revalida a disponibilidade antes de habilitar o botão e escolhe a representação compatível
    /// com o campo.</summary>
    public void Refresh()
    {
        number.Visibility = options.Visibility = Visibility.Collapsed;
        apply.IsEnabled = false;
        if (results.SelectedItem is not Field field)
        {
            current.Text = "Selecione um campo para editar.";
            return;
        }
        try
        {
            // O leitor sinaliza indisponibilidade com null. Zero pode ser um valor válido do campo.
            uint? old = read?.Invoke(field);
            if (old is null)
            {
                current.Text = "Campo indisponível nesta cena ou neste espaço.";
                return;
            }
            var exactChoice = field.Choices?.FirstOrDefault(c => c.Value == old);
            string currentLabel = field.Rule == LiveRule.Clock && old is < 1440
                ? new TimeOnly((int)old / 60, (int)old % 60).ToString("HH:mm", CultureInfo.InvariantCulture)
                : exactChoice?.Label ?? old.Value.ToString();
            // Os pontos de afeição podem estar entre dois limiares de cor. Mostre também o valor exato.
            if (field.Choices is not null && field.Name.Contains("coração", StringComparison.Ordinal))
                currentLabel = $"{field.Choices.LastOrDefault(c => c.Value <= old)?.Label ?? currentLabel} ({old})";
            current.Text = $"Valor atual: {currentLabel}";
            if (field.Choices is { } choices)
            {
                options.Visibility = Visibility.Visible;
                options.ItemsSource = choices;
                options.SelectedItem = exactChoice;
                if (options.SelectedIndex < 0)
                    options.SelectedIndex = 0;
            }
            else
            {
                number.Visibility = Visibility.Visible;
                // Quando há um único valor permitido, a ficha representa uma ação de valor fixo.
                number.Text = field.Rule == LiveRule.Clock ? currentLabel :
                    (field.Minimum == field.Maximum ? field.Minimum : old.Value).ToString();
                number.IsReadOnly = field.Minimum == field.Maximum;
                number.ToolTip = field.Rule == LiveRule.Clock ? "HH:mm em formato de 24 horas" : $"{field.Minimum} a {field.Maximum}";
            }
            apply.IsEnabled = true;
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or
            InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            current.Text = ex.Message;
        }
    }

    /// <summary>Converte a escolha em valor do catálogo. Um horário é expresso em minutos desde a
    /// meia-noite.</summary>
    private void Apply()
    {
        if (results.SelectedItem is not Field field)
            return;
        try
        {
            uint value;
            if (field.Rule == LiveRule.Clock)
            {
                if (!TimeOnly.TryParseExact(number.Text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                    throw new System.IO.InvalidDataException("Digite o horário no formato HH:mm, entre 00:00 e 23:59.");
                value = (uint)(time.Hour * 60 + time.Minute);
            }
            else if (field.Choices is not null && options.SelectedItem is Choice choice)
                value = choice.Value;
            else if (!uint.TryParse(number.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value))
                throw new System.IO.InvalidDataException("Digite um número inteiro dentro do intervalo.");
            // A conversão verifica o formato. O destino ainda precisa validar limites e campos dependentes.
            update?.Invoke(field, value);
            Refresh();
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or
            InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            error?.Invoke(ex);
        }
    }
}
