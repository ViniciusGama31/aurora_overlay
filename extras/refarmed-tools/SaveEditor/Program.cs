using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.SaveEditor;

/// <summary>Entrada do editor independente. O primeiro argumento opcional é o caminho do cartão a
/// abrir.</summary>
internal static class Program
{
    /// <summary>Abre a janela na thread STA exigida pelos diálogos do Windows.</summary>
    [STAThread]
    public static void Main(string[] args) => new Application().Run(new EditorWindow(args.FirstOrDefault()));
}

/// <summary>Gerencia um cartão e a prévia de um diário por vez, mantendo o original disponível para
/// comparação.</summary>
internal sealed class EditorWindow : Window
{
    private readonly ComboBox cards = new() { MinWidth = 185, Margin = new Thickness(0, 4, 8, 4) };
    private readonly ComboBox diaries = new() { MinWidth = 110, Margin = new Thickness(0, 4, 8, 4) };
    private readonly FieldPicker fields = new();
    private readonly TextBlock status = DesktopUi.Text("");
    private readonly ListBox preview = new() { MaxHeight = 115 };
    private readonly Button saveCopy;
    private readonly Button replace;
    private readonly Dictionary<Field, (uint Before, uint After)> changes = [];
    /// <summary>Mantém o caminho completo para abrir o cartão mesmo quando a lista exibe somente seu
    /// nome.</summary>
    private sealed record CardFile(string Path)
    {
        /// <summary>Exibe somente o nome do cartão no seletor.</summary>
        public override string ToString() => System.IO.Path.GetFileName(Path);
    }
    private string port = DesktopUi.PortPath();
    private string? source;
    private byte[] original = [];
    private DiaryCard? card;
    private Diary? diary;
    private DiaryCard.DiaryData? data;
    // Bloqueia respostas aos eventos de seleção disparados pelo próprio editor.
    private bool changing;

    /// <summary>Inicializa os seletores e conecta o editor de campos à cópia de trabalho.</summary>
    internal EditorWindow(string? cardPath)
    {
        Title = "Editor de Saves · ReFarmed";
        Width = 740;
        Height = 690;
        MinWidth = 465;
        MinHeight = 520;
        DesktopUi.Theme(this);
        var layout = new DockPanel { Margin = new Thickness(20) };
        var header = new StackPanel();
        DockPanel.SetDock(header, Dock.Top);
        header.Children.Add(DesktopUi.Heading("Editor de saves"));
        var files = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        System.Windows.Automation.AutomationProperties.SetName(cards, "Cartões da instalação");
        System.Windows.Automation.AutomationProperties.SetName(diaries, "Diário");
        files.Children.Add(cards);
        files.Children.Add(diaries);
        files.Children.Add(DesktopUi.Button("Abrir .mcd…", Browse));
        files.Children.Add(DesktopUi.Button("Pasta do port…", SelectPort));
        header.Children.Add(files);
        layout.Children.Add(header);

        var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        footer.Children.Add(DesktopUi.Text("Prévia das alterações"));
        footer.Children.Add(preview);
        var actions = new WrapPanel();
        saveCopy = DesktopUi.Button("Salvar cópia…", SaveCopy);
        replace = DesktopUi.Button("Substituir cartão original…", Replace);
        actions.Children.Add(saveCopy);
        actions.Children.Add(replace);
        footer.Children.Add(actions);
        footer.Children.Add(status);
        layout.Children.Add(footer);
        layout.Children.Add(fields);
        Content = layout;

        cards.SelectionChanged += (_, _) =>
        {
            if (!changing && cards.SelectedItem is CardFile file)
                Open(file.Path);
        };
        diaries.SelectionChanged += (_, _) =>
        {
            if (!changing && diaries.SelectedItem is Diary selected)
            {
                if (!DiscardChanges())
                {
                    Select(diaries, diary);
                    return;
                }
                OpenDiary(selected);
            }
        };
        Closing += (_, e) => e.Cancel = !DiscardChanges();
        UpdatePreview();
        ScanCards();
        if (cardPath is not null)
            Open(Path.GetFullPath(cardPath));
    }

    /// <summary>Lista os cartões da instalação em ordem estável e sugere o primeiro quando não há arquivo
    /// aberto.</summary>
    private void ScanCards()
    {
        Try(() =>
        {
            string directory = Path.Combine(port, "saves");
            string[] paths = Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.mcd").Order(StringComparer.OrdinalIgnoreCase).ToArray() : [];
            cards.ItemsSource = paths.Select(path => new CardFile(path)).ToArray();
            if (source is null && paths.Length > 0)
                cards.SelectedIndex = 0;
            else if (paths.Length == 0)
                status.Text = "Abra um cartão .mcd para selecionar um diário.";
        });
    }

    /// <summary>Reutiliza a preferência de instalação do launcher e refaz a lista de cartões
    /// disponíveis.</summary>
    private void SelectPort() => Try(() =>
    {
        if (DesktopUi.SelectPort(this, port) is string path)
        {
            port = path;
            ScanCards();
        }
    });

    /// <summary>Aceita também cartões fora da instalação, por exemplo uma cópia de segurança.</summary>
    private void Browse()
    {
        var dialog = new OpenFileDialog { Filter = "Cartão PlayStation (*.mcd)|*.mcd", CheckFileExists = true };
        string saves = Path.Combine(port, "saves");
        if (Directory.Exists(saves))
            dialog.InitialDirectory = saves;
        if (dialog.ShowDialog(this) == true)
            Open(dialog.FileName);
    }

    /// <summary>Solicita a decisão sobre pendências antes de trocar a imagem e conserva os bytes originais
    /// para detectar edições externas.</summary>
    private void Open(string path, int? select = null)
    {
        if (!DiscardChanges())
        {
            Select(cards, CardItem(source));
            return;
        }
        Try(() =>
        {
            byte[] incoming = File.ReadAllBytes(path);
            // Valide a nova imagem antes de substituir os dados usados pela prévia atual.
            var parsed = new DiaryCard(incoming);
            original = incoming;
            source = path;
            card = parsed;
            changing = true;
            cards.SelectedItem = CardItem(path);
            diaries.ItemsSource = parsed.Diaries;
            diaries.SelectedItem = parsed.Diaries.FirstOrDefault(x => x.Number == select) ?? parsed.Diaries.FirstOrDefault();
            changing = false;
            OpenDiary(diaries.SelectedItem as Diary);
        });
        if (source != path)
            Select(cards, CardItem(source));
    }

    /// <summary>Procura pelo caminho completo. Uma cópia externa pode não ter entrada na lista da
    /// instalação.</summary>
    private CardFile? CardItem(string? path) => cards.Items.OfType<CardFile>().FirstOrDefault(file =>
        file.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Recria a prévia ao trocar de diário. Se o jogador cancelar, a seleção volta ao diário
    /// anterior.</summary>
    private void OpenDiary(Diary? selected)
    {
        changes.Clear();
        data = null;
        diary = null;
        // Desvincule o diário anterior antes de tentar abrir o novo. Uma falha deve deixar o editor vazio.
        fields.Bind([], ReadField, Change, ShowError);
        UpdatePreview();
        if (card is not { } current || selected is null)
        {
            status.Text = source is null ? "Abra um cartão .mcd." : $"{Path.GetFileName(source)} está vazio.";
            return;
        }
        Try(() =>
        {
            data = current.Open(selected);
            diary = selected;
            fields.Bind(Catalog.Fields.Where(DiaryCard.DiaryData.Supports), ReadField, Change, ShowError);
            status.Text = $"{Path.GetFileName(source)} · {selected}";
        });
    }

    /// <summary>Devolve apenas os bits pertencentes à ficha ou null se o espaço estiver
    /// indisponível.</summary>
    private uint? ReadField(Field field) => data is { } document && GameFields.Available(field, document.Read)
        ? document.Read(field.Address, field.Width) & field.Mask : null;

    /// <summary>Aplica a edição à cópia em memória e registra o efeito líquido em cada campo, inclusive nos
    /// dependentes.</summary>
    private void Change(Field field, uint value)
    {
        var document = data ?? throw new InvalidOperationException("Abra um diário para editar.");
        // Capture todos os campos que serão afetados antes de alterar o documento em memória.
        var update = GameFields.Prepare(field, value, document.Read);
        var affected = update.Select(write => Catalog.Fields.First(c => c.Address == write.Address)).ToArray();
        var before = affected.ToDictionary(c => c, c => document.Read(c.Address, c.Width));
        document.Set(field, value);
        foreach (var item in affected)
        {
            // A comparação deve partir do primeiro valor, mesmo depois de várias edições da mesma ficha.
            uint from = changes.TryGetValue(item, out var previous) ? previous.Before : before[item];
            uint to = document.Read(item.Address, item.Width);
            if (from == to)
                changes.Remove(item);
            else
                changes[item] = (from, to);
        }
        UpdatePreview();
        status.Text = "Edite outro campo ou salve as alterações.";
    }

    /// <summary>Mostra somente diferenças reais e permite salvar quando há pelo menos uma
    /// pendência.</summary>
    private void UpdatePreview()
    {
        preview.ItemsSource = changes.Count == 0 ? ["Nenhuma alteração pendente."] : changes
            .Select(change => $"{change.Key.Name}  ·  {Label(change.Key, change.Value.Before)} → {Label(change.Key, change.Value.After)}")
            .ToArray();
        replace.IsEnabled = saveCopy.IsEnabled = changes.Count > 0;
    }

    /// <summary>Preserva o valor numérico quando a tabela de opções não contém uma descrição exata.</summary>
    private static string Label(Field field, uint value) =>
        field.Choices?.FirstOrDefault(choice => choice.Value == value)?.Label ?? value.ToString();

    /// <summary>Exporta o cartão com outro nome sem transferir a sessão de edição para o novo
    /// arquivo.</summary>
    private void SaveCopy() => Try(() =>
    {
        if (source is null)
            return;
        var dialog = new SaveFileDialog
        {
            Filter = "Cartão PlayStation (*.mcd)|*.mcd", DefaultExt = ".mcd", AddExtension = true,
            FileName = Path.GetFileNameWithoutExtension(source) + "-editado.mcd",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialog.ShowDialog(this) != true)
            return;
        // Dentro de saves, a troca de um cartão existente precisa passar pela confirmação e pelo backup
        // de Replace.
        if (Path.GetFullPath(source).Equals(Path.GetFullPath(dialog.FileName), StringComparison.OrdinalIgnoreCase) ||
            (Path.GetFullPath(dialog.FileName).StartsWith(Path.TrimEndingDirectorySeparator(Path.Combine(port, "saves")) +
                Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(dialog.FileName)))
            throw new IOException("Escolha outro nome para a cópia. Use a opção de substituição para trocar um cartão existente.");
        WriteCard(dialog.FileName, BuildOutput(), false);
        status.Text = $"Cópia salva em {dialog.FileName}";
    });

    /// <summary>Exige confirmação e cria uma cópia de recuperação do cartão completo antes de substituir o
    /// original.</summary>
    private void Replace() => Try(() =>
    {
        if (source is not string path || diary is not Diary current)
            return;
        EnsureClosed();
        if (MessageBox.Show(this, $"Substituir {Path.GetFileName(path)}? O cartão original será copiado para o backup.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        // O jogador pode ter aberto o jogo ou outro editor durante o diálogo de confirmação.
        EnsureClosed();
        CheckOriginal(path);
        byte[] output = BuildOutput();
        string backups = Path.Combine(DesktopUi.Storage, "backups");
        Directory.CreateDirectory(backups);
        string backup = Path.Combine(backups, $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.mcd");
        File.WriteAllBytes(backup, original);
        WriteCard(path, output, true);
        changes.Clear();
        Open(path, current.Number);
        status.Text = $"Cartão substituído. Backup em {backup}";
    });

    /// <summary>Reabre o diário no cartão produzido para validar a serialização antes de tocar no
    /// disco.</summary>
    private byte[] BuildOutput()
    {
        if (card is null || diary is null || data is null)
            throw new InvalidOperationException("Abra um diário para editar.");
        byte[] output = card.Export(diary, data);
        var check = new DiaryCard(output);
        _ = check.Open(check.Diaries.Single(d => d.Number == diary.Number));
        return output;
    }

    /// <summary>Grava o arquivo temporário na pasta de destino e só então efetiva a cópia ou a
    /// substituição.</summary>
    private void WriteCard(string path, byte[] output, bool replacing)
    {
        string staging = Path.Combine(Path.GetDirectoryName(path)!, $".refarmed-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(output);
                // Conclua a gravação dos bytes no disco antes de promover o temporário para o destino.
                stream.Flush(true);
            }
            if (replacing)
            {
                // O jogo pode ter sido iniciado ou o cartão atualizado enquanto o usuário confirmava a
                // operação.
                EnsureClosed();
                CheckOriginal(path);
                File.Replace(staging, path, null);
            }
            else
                File.Move(staging, path, true);
        }
        finally
        {
            File.Delete(staging);
        }
    }

    /// <summary>Interrompe a substituição quando o conteúdo em disco diverge do cartão que originou a
    /// prévia.</summary>
    private void CheckOriginal(string path)
    {
        if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
            throw new IOException("O cartão mudou desde a abertura. Reabra o arquivo antes de substituir.");
    }

    /// <summary>Evita substituir um cartão enquanto uma instância do jogo pode estar usando ou gravando o
    /// arquivo.</summary>
    private static void EnsureClosed()
    {
        var games = Process.GetProcessesByName("HarvestMoonBTN");
        foreach (var game in games)
            game.Dispose();
        if (games.Length != 0)
            throw new IOException("Feche o jogo antes de substituir o cartão.");
    }

    /// <summary>Autoriza a troca ou o fechamento somente se não houver pendências ou se o jogador
    /// aceitar descartá-las.</summary>
    private bool DiscardChanges() => changes.Count == 0 || MessageBox.Show(this,
        "Descartar as alterações pendentes neste diário?", Title, MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    /// <summary>Atualiza a seleção programaticamente sem reentrar nos eventos de troca de arquivo ou
    /// diário.</summary>
    private void Select(ComboBox list, object? value)
    {
        changing = true;
        list.SelectedItem = value;
        changing = false;
    }

    /// <summary>Encaminha falhas esperadas de leitura e validação à própria janela, mantendo o editor
    /// aberto.</summary>
    private void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            ShowError(ex);
        }
    }

    /// <summary>Exibe a falha no rodapé sem abrir um segundo diálogo sobre o editor.</summary>
    private void ShowError(Exception error) => status.Text = error.Message;
}
