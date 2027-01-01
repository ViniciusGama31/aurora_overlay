using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

// A miniatura e o mapa ampliado compartilham a amostra sem desmontar a ferramenta em edição.
internal sealed partial class IntegratedWindow
{
    private readonly FarmBoard overview=new(true) { Width=84,Height=60,Cursor=Cursors.Hand };
    private readonly FarmBoard board=new(false) { Height=280,Cursor=Cursors.Hand,ClipToBounds=true };
    private readonly DockPanel mapPage=new() { Visibility=Visibility.Collapsed };
    private readonly TextBlock mapTitle=Label("Mapa da fazenda",15);
    private readonly TextBlock mapLine=Label("Aguardando partida",13,Brushes.Wheat);
    private readonly TextBlock mapInfo=Label("",15), mapFocus=Label("",15), mapRisk=Label("",14,Brushes.Wheat);
    private readonly StackPanel animalList=new();
    private readonly Dictionary<string,Button> animalButtons=new();
    private string? animal;
    private int square=-1;
    private bool safeNight;
    /// <summary>Preferência local dos avisos de abrigo, independente dos ajustes do jogo.</summary>
    private string NoticePath=>Path.Combine(storagePath ?? DesktopUi.Storage,"mapa-avisos.txt");
    private bool notices=true;
    private Button noticeButton=null!;
    /// <summary>Indica se o mapa ampliado ocupa a lateral e deve bloquear a troca automática de aba.</summary>
    internal bool MapOpen=>mapPage.Visibility==Visibility.Visible;
    /// <summary>Converte o minuto da leitura do terreno em hora e minuto para a legenda do mapa.</summary>
    private static string At(int time)=>$"{time/60:00}:{time%60:00}";
    /// <summary>Retira linhas vazias do leiaute e evita atualizar o texto quando o conteúdo permanece igual.</summary>
    private static void WriteLine(TextBlock line,string value)
    {
        if(line.Text!=value) line.Text=value;
        line.Visibility=value.Length==0 ? Visibility.Collapsed:Visibility.Visible;
    }
    /// <summary>Envolve os resumos e a ficha de seleção no mesmo cartão visual.</summary>
    private static Border PanelCard(UIElement child, Brush background) => new AuroraCard()
    {
        Background=background,CornerRadius=new CornerRadius(9),Padding=new Thickness(6,3,6,3),
        Margin=new Thickness(3,2,3,4),Child=child
    };

    private Border summaryCard=null!;
    private readonly Grid mapLayout=new();
    private readonly StackPanel details=new();
    private readonly TextBlock mapLegend=Label("P jogador   D cão   C cavalo   G galinha\nV vaca   O ovelha   B cesta\n\nNúmero agrupa animais. Clique de novo para alternar. Relógio indica última posição.\n\nTraço vermelho para regar, ponto azul para regado e quadrado dourado para colher. Selecione a célula para conferir.",14,Brushes.Wheat);

    // A mudança de tamanho do mapa preserva o espaço reservado à janela do jogo.
    /// <summary>Adapta o quadro e os detalhes à largura e à altura disponíveis para o mapa.</summary>
    private void FitMap()
    {
        if (summaryCard==null) return;
        bool wide=IsDashboard && ActualWidth>=810;
        var brand=(DockPanel)titlePlaque.Child;
        bool inline=!usingBoard && !IsDashboard && ActualWidth>=940;
        // O cartão tem um único pai no WPF. Remova-o da área anterior antes de encaixá-lo na outra.
        if (usingBoard) { /* O editor já é o proprietário do cartão. */ }
        else if (IsDashboard)
        {
            if (summaryCard.Parent != root)
            {
                if (summaryCard.Parent is Panel owner) owner.Children.Remove(summaryCard);
                Grid.SetColumnSpan(summaryCard, 2);
                root.Children.Add(summaryCard);
            }
        }
        else if (inline && summaryCard.Parent!=brand)
        {
            if (summaryCard.Parent is Panel owner) owner.Children.Remove(summaryCard);
            DockPanel.SetDock(summaryCard,Dock.Right);
            brand.Children.Insert(0,summaryCard);
        }
        else if (!inline && summaryCard.Parent!=sideGrid)
        {
            if (summaryCard.Parent is Panel owner) owner.Children.Remove(summaryCard);
            DockPanel.SetDock(summaryCard,Dock.Top);
            sideGrid.Children.Insert(1,summaryCard);
        }
        summaryCard.Width=inline?Math.Clamp(ActualWidth*.235,266,354):double.NaN;
        summaryCard.Margin=inline?new Thickness(6,0,0,0):new Thickness(3,2,3,4);
        overview.Width=inline?65:84;
        overview.Height=inline?46:60;
        mapLayout.ColumnDefinitions[1].Width=wide?new GridLength(.65,GridUnitType.Star):new GridLength(0);
        Grid.SetRow(details,wide?0:1);
        Grid.SetColumn(details,wide?1:0);
        details.Margin=wide?new Thickness(10,0,0,4):new Thickness(0,3,0,2);
    }

    /// <summary>Prepara as camadas, os seletores e o painel de detalhes da fazenda.</summary>
    private void InstallMap()
    {
        try { notices=!File.Exists(NoticePath) || File.ReadAllText(NoticePath).Trim()!="0"; }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { notices=true; }
        var summary=new DockPanel();
        overview.Pick=(_,_)=>ShowFarmMap();
        overview.ToolTip="Ampliar mapa da fazenda";
        summary.Children.Add(overview);
        var more=Button("Ampliar",ShowFarmMap);
        more.VerticalAlignment=VerticalAlignment.Center;
        more.MinWidth=72;
        AutomationProperties.SetName(more,"Ampliar mapa da fazenda");
        DockPanel.SetDock(more,Dock.Right);
        summary.Children.Add(more);
        var text=new StackPanel { VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0) };
        mapTitle.FontWeight=FontWeights.Bold;
        foreach(var line in new[]{mapTitle,mapLine})
        {
            line.Margin=new Thickness(1,0,1,0);
            line.TextWrapping=TextWrapping.NoWrap;
            line.TextTrimming=TextTrimming.CharacterEllipsis;
            text.Children.Add(line);
        }
        summary.Children.Add(text);
        summaryCard=PanelCard(summary,Accent);
        summaryCard.Cursor=Cursors.Hand;
        summaryCard.MouseLeftButtonUp+=(_,args)=>{args.Handled=true;ShowFarmMap();};
        AutomationProperties.SetName(summaryCard,"Fazenda · abrir visão ampliada");
        var back=Button("← Voltar",()=>mapPage.Visibility=Visibility.Collapsed);
        var header=new DockPanel();
        var name=Label("Mapa da fazenda",22);
        name.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(back,Dock.Right);
        header.Children.Add(back);
        header.Children.Add(name);
        DockPanel.SetDock(header,Dock.Top);
        mapPage.Children.Add(header);
        var body=new StackPanel();
        var layers=new UniformGrid { Columns=4 };
        foreach(var (key,caption) in new[]{(FarmBoard.Layers.Animals,"Animais"),(FarmBoard.Layers.Planting,"Cultivo"),
            (FarmBoard.Layers.Objects,"Objetos"),(FarmBoard.Layers.Basket,"Cesta")})
        {
            var item=Button("✓ "+caption,()=>{});
            item.Tag=true;
            item.FontSize=13;
            item.Padding=new Thickness(1,3,1,3);
            item.Click+=(_,_)=>{
                // A máscara é exclusiva do mapa ampliado. A miniatura continua exibindo todas as camadas.
                board.VisibleLayers^=key;
                bool on=board.VisibleLayers.HasFlag(key);
                item.Tag=on; item.Content=(on?"✓ ":"+ ")+caption;
                if(!board.VisibleLayers.HasFlag(FarmBoard.Layers.Animals)) animal=null;
                RenderDetails();
            };
            if(key==FarmBoard.Layers.Animals) animalsLayer=item;
            layers.Children.Add(item);
        }
        body.Children.Add(layers);
        board.SizeChanged+=(_,_)=>board.Height=Math.Clamp(board.ActualWidth*43/60,174,418);
        board.Pick=(key,index)=>{ animal=key; square=index; RenderDetails(); };
        AutomationProperties.SetName(board,"Terreno externo e animais. A lista por nome fica abaixo.");
        body.Children.Add(board);
        body.Children.Add(PanelCard(mapFocus,Accent));
        details.Children.Add(Label("Campo",20));
        details.Children.Add(PanelCard(mapInfo,Accent));
        details.Children.Add(mapRisk);
        details.Children.Add(Label("Animais e cuidados",20));
        details.Children.Add(animalList);
        details.Children.Add(Label("Como ler o mapa",18));
        details.Children.Add(mapLegend);
        noticeButton=Button("",ToggleNotices);
        SetNoticeTitle();
        details.Children.Add(noticeButton);
        mapLayout.ColumnDefinitions.Add(new ColumnDefinition());
        mapLayout.ColumnDefinitions.Add(new ColumnDefinition());
        mapLayout.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        mapLayout.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        mapLayout.Children.Add(body);
        mapLayout.Children.Add(details);
        var area=new ScrollViewer { Content=mapLayout,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        mapPage.Children.Add(area);
        FitMap();
        var host=new Grid();
        mapPage.Background=new SolidColorBrush(Color.FromRgb(55,33,21));

        // A segunda camada cobre a primeira. Voltar apenas a oculta e preserva os campos e a rolagem.
        host.Children.Add(sideGrid);
        host.Children.Add(mapPage);
        side.Child=host;
    }

    /// <summary>Mostra no botão qual ação está disponível de acordo com o estado dos avisos da fazenda.</summary>
    private void SetNoticeTitle()=>noticeButton.Content=notices ? "✓ Avisos de clima e fim do dia · desativar" : "Ativar avisos de clima e fim do dia";
    /// <summary>
    /// Persiste a preferência dos alertas de clima e fim de dia sem modificar opções da partida.
    /// </summary>
    private void ToggleNotices()
    {
        try
        {
            Directory.CreateDirectory(DesktopUi.Storage);
            File.WriteAllText(NoticePath,notices?"0":"1");
            notices=!notices;
            SetNoticeTitle();
            UpdateSurvey(overview.Sample,safeNight);
        }
        catch(Exception e) when(e is UnauthorizedAccessException or IOException)
        { noticeButton.Content="Não foi possível salvar. Tentar novamente"; }
    }

    /// <summary>Exibe o mapa ampliado desde o início e mantém a ferramenta anterior por baixo dele.</summary>
    internal void ShowFarmMap()
    {
        mapPage.Visibility=Visibility.Visible;
        ((ScrollViewer)mapPage.Children[1]).ScrollToHome();
        RenderDetails();
    }
    /// <summary>Atualiza a miniatura e só recompõe os detalhes quando a página do mapa estiver aberta.</summary>
    internal void UpdateSurvey(FarmSurvey? current,bool noWildDog=false)
    {
        // Uma mesma chave de animal ou posição pode ter outro significado em uma nova partida ou data.
        if(overview.Sample?.Identity!=current?.Identity || overview.Sample?.Date!=current?.Date)
        {
            square=-1;
            animal=null;
        }
        safeNight=noWildDog;
        overview.Show(current,null,-1);
        mapLine.ToolTip=null;
        string title="Mapa da fazenda",line="Aguardando leitura";
        if(current is {} s)
        {
            title=s.InField ? "Fazenda · agora" : s.Field is {} f ? "Terreno às "+At(f.Minute) : "Mapa da fazenda";
            line=s.InField ? $"{s.Outside} fora · {s.Animals.Count} no total" :
                s.LastSeen>0 ? $"{s.LastSeen} com histórico" : "Visite o terreno";
            if (s.InField && s.Field is {} growing && ActualWidth>=740 && IsDashboard)
                line+=$"     ·     Regar {growing.Counts.ToWater}     ·     Colher {growing.Counts.ToHarvest}";
            if(Warning(s) is { Length:>0 } warning)
            {
                line="! "+warning;
                mapLine.ToolTip=warning;
            }
            else mapLine.ToolTip=null;
        }
        WriteLine(mapTitle,title);
        WriteLine(mapLine,line);
        if(MapOpen) RenderDetails();
    }

    /// <summary>
    /// Avalia animais expostos, clima previsto e horário para apresentar avisos de risco contextuais.
    /// </summary>
    private string Warning(FarmSurvey s)
    {
        if(!notices) return "";
        // A checagem de abrigo se aplica às aves, vacas e ovelhas que estão no exterior.
        int outCount=s.Animals.Count(a=>a.Area==1 && a.Species is FarmSpecies.Cow or FarmSpecies.Sheep or FarmSpecies.Hen);
        if(outCount==0) return "";
        // Madrugada anterior às 6h ainda conta como fim do dia iniciado na manhã anterior.
        bool late=FarmTrail.Order(s.Minute)>=18*60;
        string weather=s.Tomorrow switch { 1=>"Chuva",2=>"Neve",3=>"Furacão",4=>"Nevasca",_=>"" };
        if(!late && weather=="") return "";
        string detail=weather!="" ? weather+" amanhã":"Fim do dia";
        return detail+" · "+(s.InField?"confira "+outCount+" fora do abrigo":"verifique os abrigos")+
            (late && !safeNight ? " · risco de cães selvagens":"");
    }

    /// <summary>
    /// Mostra a ficha do animal ou canteiro selecionado, diferenciando posições atuais das históricas.
    /// </summary>
    private void RenderDetails()
    {
        var s=overview.Sample;
        if(animal!=null && s?.Animals.Any(a=>a.Key==animal)!=true) animal=null;
        board.Show(s,animal,square);
        if(s==null)
        {
            WriteLine(mapFocus,"Aguardando dados da partida.");
            WriteLine(mapInfo,"");
            WriteLine(mapRisk,"");
            animalButtons.Clear();
            animalList.Children.Clear();
            return;
        }
        var field=s.Field;
        var a=s.Animals.FirstOrDefault(v=>v.Key==animal);
        string focus=a!=null ? $"{a.Name} · {a.Kind} · {a.Where}\nAfeto {a.Affection}/255 · {a.Details}"+
            (a.Pending==null ? "" : "\nA fazer · "+a.Pending) :
            square>=0 && field!=null ? $"Coluna {square%45+1} · linha {square/45+1} · {field.Tiles[square].Description}" :
            "Clique no mapa ou escolha um animal abaixo.";
        WriteLine(mapFocus,focus);
        WriteLine(mapInfo,(field==null?"Visite o exterior da fazenda para ler os canteiros.":
            (s.InField?"Terreno externo":"Última leitura às "+At(field.Minute))+
            $" · {field.Counts.ToWater} para regar · {field.Counts.ToHarvest} para colher\n"+
            $"{field.Tiles.Count(t=>t.Cover==GroundCover.Free)} livres · {field.Tiles.Count(t=>t.Cover==GroundCover.Pasture)} de pasto pronto")+
            "\n"+s.Basket);
        WriteLine(mapRisk,Warning(s));
        // Só recrie a lista quando mudar o conjunto de chaves. Posição e cuidados atualizam os botões existentes.
        if(s.Animals.Count!=animalButtons.Count || s.Animals.Any(p=>!animalButtons.ContainsKey(p.Key)))
        {
            animalList.Children.Clear();
            animalButtons.Clear();
            foreach(var resident in s.Animals)
            {
                string key=resident.Key;
                var row=Button("",()=>{
                    animal=key; square=-1;
                    if(!board.VisibleLayers.HasFlag(FarmBoard.Layers.Animals))
                    {
                        board.VisibleLayers|=FarmBoard.Layers.Animals;
                        animalsLayer!.Tag=true;
                        animalsLayer.Content="✓ Animais";
                    }
                    RenderDetails();
                    ((ScrollViewer)mapPage.Children[1]).ScrollToHome();
                });
                animalButtons.Add(key,row);
                animalList.Children.Add(row);
            }
        }
        foreach(var resident in s.Animals)
        {
            var row=animalButtons[resident.Key];
            string caption=(resident.Key==animal?"✓ ":"")+resident.Name+" · "+resident.Where+
                (resident.Pending!=null?"\n"+resident.Pending:"");
            row.Tag=resident.Key==animal;
            if(!Equals(row.Content,caption)) row.Content=caption;
        }
    }
    private Button? animalsLayer;
}
