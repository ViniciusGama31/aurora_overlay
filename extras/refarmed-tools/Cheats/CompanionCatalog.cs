using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using static Refarmed.Tools.Cheats.IntegratedWindow;

namespace Refarmed.Tools.Cheats;

// Projeção visual do catálogo e dos atalhos do Início. A marca de favorito pertence à preferência local.
internal sealed partial class Companion
{
    private bool pinnedOnly;
    // A referência ao item é o identificador do catálogo. A posição muda quando o usuário filtra a lista.
    private string? lastCatalogId;
    private readonly List<(Button Control, PanelEntry Entry)> homeActions=new();

    /// <summary>
    /// Combina a ficha com seu estado de fixação para mostrar categoria ou controle de efeito na lista.
    /// </summary>
    private sealed record CatalogRow(PanelEntry Entry,bool Pinned)
    {
        /// <summary>Nome do comando usado na busca e no título da linha.</summary>
        public string Title => Entry.Name;
        /// <summary>Indica a categoria ou a ação de ligar e desligar, com uma estrela para favoritos.</summary>
        public string Kind => (Pinned ? "★  " : "")+(Entry.Effect!=Refarmed.Tools.Cheats.Effect.None ? "Ligar / desligar" : Entry.Category)+"   ›";
        /// <summary>Usa o nome do comando quando um controle WPF solicita a representação textual da linha.</summary>
        public override string ToString()=>Entry.Name;
    }

    /// <summary>Mantém a indicação de tipo à direita ao truncar o título em painéis estreitos.</summary>
    private static DataTemplate ResultTemplate()
    {
        var layout=new FrameworkElementFactory(typeof(DockPanel));
        var kind=new FrameworkElementFactory(typeof(TextBlock));
        kind.SetBinding(TextBlock.TextProperty,new Binding(nameof(CatalogRow.Kind)));
        kind.SetValue(DockPanel.DockProperty,Dock.Right);
        kind.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        kind.SetValue(FrameworkElement.MarginProperty,new Thickness(7,0,3,0));
        kind.SetValue(TextBlock.FontSizeProperty,13d);
        kind.SetValue(FrameworkElement.MaxWidthProperty,138d);
        kind.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        kind.SetValue(TextBlock.TextAlignmentProperty,TextAlignment.Right);
        // O DockPanel reserva primeiro o espaço do tipo e deixa o título ocupar a largura restante.
        layout.AppendChild(kind);
        var title=new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty,new Binding(nameof(CatalogRow.Title)));
        title.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        title.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        title.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        title.SetValue(FrameworkElement.MarginProperty,new Thickness(3,0,0,0));
        layout.AppendChild(title);
        return new DataTemplate { VisualTree=layout };
    }

    /// <summary>Cria o grupo de botões de uma seção do Início e registra quais ações serão atualizadas.</summary>
    private void HomeGroup(StackPanel body,IReadOnlyList<PanelEntry> entries)
    {
        var grid=new UniformGrid { Columns=1 };
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth>=690?2:1;
        foreach(var entry in entries)
        {
            // O Início e a aba Cheats reutilizam o mesmo editor, com destinos de retorno diferentes.
            var button=Button(entry.Name,()=>OpenIntegratedCheat(entry,"Início"));
            button.ToolTip=entry.Category+" · editar e definir atalho";
            AutomationProperties.SetName(button,entry.Name);
            homeActions.Add((button,entry));
            grid.Children.Add(button);
        }
        body.Children.Add(grid);
    }

    /// <summary>Atualiza as ações já exibidas sem reconstruir os controles a cada leitura da partida.</summary>
    private void RefreshHomeActions(GameSession? active)
    {
        foreach(var (control,entry) in homeActions)
        {
            if(entry.Effect==Refarmed.Tools.Cheats.Effect.None) continue;
            bool on=active?.Effects.HasFlag(entry.Effect)==true;
            // Tag guarda o estado já desenhado. Evite recriar o conteúdo a cada atualização do relógio.
            if(Equals(control.Tag,on)) continue;
            control.Tag=on;
            control.Content=on ? "✓ "+entry.Name+" · ligado" : entry.Name;
        }
    }
}
