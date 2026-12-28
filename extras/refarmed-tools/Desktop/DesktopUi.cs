using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Refarmed.Tools.Desktop;

/// <summary>Utilitários WPF compartilhados pelo launcher e pelo editor de cartões. As preferências ficam no
/// perfil local do usuário.</summary>
public static class DesktopUi
{
    private static string DefaultPort => AppContext.BaseDirectory;
    public static string Storage { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefarmedTools");

    /// <summary>Recupera a última pasta configurada, inclusive se a instalação precisar ser validada
    /// novamente.</summary>
    public static string PortPath()
    {
        try
        {
            return File.ReadAllText(Path.Combine(Storage, "port-path.txt")).Trim() is { Length: > 0 } path
                ? path : DefaultPort;
        }
        catch (IOException) { return DefaultPort; }
        catch (UnauthorizedAccessException) { return DefaultPort; }
    }

    /// <summary>Confirma a presença do executável antes de guardar a escolha. Cancelar preserva a
    /// configuração anterior.</summary>
    public static string? SelectPort(Window window, string current)
    {
        var dialog = new OpenFolderDialog { Title = "Escolha a pasta do port" };
        if (Directory.Exists(current))
            dialog.InitialDirectory = current;
        if (dialog.ShowDialog(window) != true)
            return null;
        if (!File.Exists(Path.Combine(dialog.FolderName, "HarvestMoonBTN.exe")))
            throw new IOException("A pasta escolhida não contém HarvestMoonBTN.exe.");
        Directory.CreateDirectory(Storage);
        File.WriteAllText(Path.Combine(Storage, "port-path.txt"), dialog.FolderName);
        return dialog.FolderName;
    }

    /// <summary>Define as cores e a tipografia das janelas auxiliares, independentes dos recursos visuais do
    /// painel integrado.</summary>
    public static void Theme(Window window)
    {
        window.FontFamily = new FontFamily("Segoe UI");
        window.FontSize = 14;
        window.Background = Brush("#F5F2E6");
        window.Foreground = Brush("#263629");
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    public static SolidColorBrush Brush(string color) =>
        new((Color)ColorConverter.ConvertFromString(color));

    public static TextBlock Text(string value, double size = 14) => new()
    {
        Text = value,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 8)
    };

    public static TextBlock Heading(string value) => new()
    {
        Text = value, FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12)
    };

    /// <summary>Associa a ação ao clique e aplica o tamanho e as margens comuns às janelas
    /// auxiliares.</summary>
    public static Button Button(string caption, Action action)
    {
        var button = new Button
        {
            Content = caption, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 4, 8, 4),
            Background = Brush("#E1E8D6"), Foreground = Brush("#263629"), BorderBrush = Brush("#A9B79D"),
            MinHeight = 32
        };
        button.Click += (_, _) => action();
        return button;
    }
}
