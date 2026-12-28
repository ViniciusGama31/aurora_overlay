using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

/// <summary>Desenha o terreno e o pátio com uma projeção comum à miniatura, à ampliação e aos cliques.</summary>
internal sealed class FarmBoard(bool small) : FrameworkElement
{
    /// <summary>Camadas combináveis do mapa. O jogador e os edifícios permanecem como referências fixas.</summary>
    [Flags] internal enum Layers { Animals=1, Planting=2, Objects=4, Basket=8, All=15 }
    /// <summary>Máscara aplicada na próxima renderização da superfície.</summary>
    internal Layers VisibleLayers { get; set; }=Layers.All;
    /// <summary>Devolve a chave do animal ou o índice da célula. O par nulo e −1 indica um clique fora do campo.</summary>
    internal Action<string?,int>? Pick;
    /// <summary>Última leitura fornecida pelo painel. Uma leitura nula remove os marcadores dinâmicos.</summary>
    internal FarmSurvey? Sample { get; private set; }
    private string? selected;
    private int cell=-1;
    private readonly List<(Point At,List<FarmResident> Group)> targets=new();
    /// <summary>Cria um pincel RGB imutável que pode ser reutilizado em todos os desenhos do mapa.</summary>
    private static SolidColorBrush Ink(uint hex)
    {
        var b=new SolidColorBrush(Color.FromRgb((byte)(hex>>16),(byte)(hex>>8),(byte)hex));
        b.Freeze();
        return b;
    }
    private static readonly Brush Meadow=Ink(0x96b372), Earth=Ink(0xe2bb79), Brown=Ink(0x503121),
        Ivory=Ink(0xfff5d9), Roof=Ink(0x99452c), River=Ink(0x255979), Pine=Ink(0x204e3b),
        Gold=Ink(0xffdb60);
    private static readonly Brush Shade=new SolidColorBrush(Color.FromArgb(40,72,39,15));
    private static readonly Brush TileStripe=new SolidColorBrush(Color.FromArgb(24,125,69,32));
    private static readonly Brush Sunlight=new SolidColorBrush(Color.FromArgb(66,255,240,160));
    private static readonly Brush Timber=Ink(0x83432b), Thatch=Ink(0xe69a4e), Leaf=Ink(0x396046);
    private static readonly Pen Boundary=new(TileStripe,1), Glint=new(Sunlight,1.5);
    private static readonly Pen Frame=new(Brown,1.3), Light=new(Ivory,1.5), Ring=new(Gold,2.5);
    // Cada posição corresponde ao valor numérico de GroundCover. Atualize a paleta ao ampliar o enum.
    private static readonly Brush[] Paint=new uint[]{0x9d8871,0xe2bb79,0x973e1f,0x226f97,0x5c803d,0xffde48,
        0x71983d,0x1c643e,0x687335,0x75503b,0x827968,0x56595b,0x633620,0x905522,0x942912}.Select(Ink).ToArray();
    private static readonly Typeface Face=new(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    // A grade de 45 × 25 começa na coluna 10 e na linha 13 da área de 60 × 43.
    // As margens acomodam o pátio e os edifícios, inclusive fora da área cultivável.
    private const int Left=10, Top=13, WidthTiles=60, HeightTiles=43;
    /// <summary>Escala uniforme que preserva o formato quadrado de cada célula.</summary>
    private double Step=> Math.Min(ActualWidth/WidthTiles,ActualHeight/HeightTiles);
    /// <summary>Origem do campo no desenho centralizado, incluindo as margens do pátio.</summary>
    private Point Offset=>new((ActualWidth-WidthTiles*Step)/2+Left*Step,(ActualHeight-HeightTiles*Step)/2+Top*Step);
    /// <summary>Converte posições do terreno em coordenadas locais do controle.</summary>
    private Point Project(FarmPoint p)=>new(Offset.X+p.X*Step,Offset.Y+p.Y*Step);
    private DrawingGroup? ground;
    private Layers painted;
    private Size dimensions;
    private SurveyTile[]? tiles;

    /// <summary>Atualiza os dados usados para desenhar a próxima imagem do mapa.</summary>
    internal void Show(FarmSurvey? sample,string? key,int index)
    {
        Sample=sample;
        selected=key;
        cell=index;
        InvalidateVisual();
    }
    /// <summary>
    /// Resolve primeiro os marcadores selecionáveis antes de converter o clique em uma célula do campo.
    /// </summary>
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(Step<=0 || Pick==null) return;
        e.Handled=true;
        var cursor=e.GetPosition(this);
        if(!small)
        {
            foreach(var target in targets.OrderBy(t=>(t.At-cursor).Length))
            {
                if((cursor-target.At).Length>14) continue;
                // Se a seleção anterior não pertencer ao grupo, FindIndex retorna −1 e o ciclo começa no primeiro.
                int i=target.Group.FindIndex(a=>a.Key==selected);
                Pick(target.Group[(i+1)%target.Group.Count].Key,-1);
                return;
            }
        }
        // Inverta a projeção antes de converter em inteiro. Truncar uma coordenada negativa
        // logo fora do campo poderia selecionar a primeira linha ou coluna.
        var pos=(cursor-Offset)/Step;
        int id=pos.X is >=0 and <45 && pos.Y is >=0 and <25 ? (int)pos.X+45*(int)pos.Y : -1;
        Pick(null,id);
    }

    /// <summary>Centraliza cada rótulo no marcador usando a densidade de pixels do monitor atual.</summary>
    private void Text(DrawingContext ctx,string value,Point at,double size,Brush brush)
    {
        var text=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            Face,size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        ctx.DrawText(text,new Point(at.X-text.Width/2,at.Y-text.Height/2));
    }
    /// <summary>Desenha as referências de terreno e as camadas habilitadas na projeção atual.</summary>
    private void DrawTerrain(DrawingContext dc)
    {
        double s=Step;
        Point o=Offset;
        dc.DrawRoundedRectangle(Meadow,null,new Rect(Project(new(-Left,-Top)),new Size(s*WidthTiles,s*HeightTiles)),5,5);
        var rect=new Rect(o,new Size(s*45,s*25));
        dc.DrawRoundedRectangle(Shade,null,new Rect(o.X-2,o.Y-1,rect.Width+4,rect.Height+5),3,3);
        dc.DrawRectangle(Earth,Frame,rect);
        if(!small)
        {
            // Faixas de três colunas destacam a largura de um canteiro sem desenhar uma grade densa.
            for(int col=0;col<45;col+=6)
                dc.DrawRectangle(TileStripe,null,new Rect(o.X+col*s,o.Y,3*s,25*s));
            for(int row=3;row<25;row+=3)
                dc.DrawLine(Boundary,new(o.X,o.Y+row*s),new(o.X+45*s,o.Y+row*s));
            for(int col=5;col<45;col+=5)
                Text(dc,col.ToString(CultureInfo.InvariantCulture),new(o.X+(col-.5)*s,o.Y+27*s),10,Pine);
            foreach(var n in new[]{5,10,15,20,25})
                Text(dc,n.ToString(CultureInfo.InvariantCulture),new(o.X+47*s,o.Y+(n-.5)*s),10,Pine);
        }
        foreach(var (x,z,label) in new[]{(-4776,4034,"Casa"),(1272,3048,"Celeiro"),(4573,3552,"Estábulo"),(-5952,-7056,"Galinheiro")})
        {
            Point p=Project(FarmPoint.FromWorld(x,z));
            double w=small?6*s:Math.Max(6*s,label=="Galinheiro"?57:43);
            dc.DrawRoundedRectangle(Shade,null,new Rect(p.X-w/2+2,p.Y-2*s,w,2*s+3),2,2);
            dc.DrawRoundedRectangle(Ivory,Frame,new Rect(p.X-w/2,p.Y-3*s,w,3*s),2,2);
            if(!small)
            {
                dc.DrawRectangle(Timber,null,new Rect(p.X+w*.22,p.Y-5.4*s,s,s*2));
                var roof=new StreamGeometry();
                using(var path=roof.Open())
                {
                    path.BeginFigure(new(p.X-w*.57,p.Y-s*2.6),true,true);
                    path.LineTo(new(p.X-w*.37,p.Y-5*s),true,false);
                    path.LineTo(new(p.X+w*.37,p.Y-5*s),true,false);
                    path.LineTo(new(p.X+w*.57,p.Y-s*2.6),true,false);
                }
                dc.DrawGeometry(label=="Estábulo"?Pine:Roof,Frame,roof);
                dc.DrawLine(Glint,new(p.X-w*.35,p.Y-4.7*s),new(p.X+w*.35,p.Y-4.7*s));
                dc.DrawEllipse(Thatch,Frame,new(p.X,p.Y-3.6*s),s*.6,s*.6);
                Text(dc,label,new(p.X,p.Y-1.3*s),Math.Clamp(s*1.6,10,13),Brown);
            }
            else dc.DrawRoundedRectangle(Roof,null,new Rect(p.X-w*.56,p.Y-4*s,w*1.12,1.55*s),1,1);
        }
        if(tiles==null)
        {
            if(!small) Text(dc,"Terreno sem leitura",Project(new(22.5,12)),15,Brown);
            return;
        }
        for(int i=0;i<tiles.Length;i++)
        {
            GroundCover k=tiles[i].Cover;
            if(k==GroundCover.Free || (VisibleLayers&(k is >=GroundCover.Dry and <=GroundCover.Pasture ?
                Layers.Planting:Layers.Objects))==0) continue;
            double x=o.X+i%45*s,y=o.Y+i/45*s;
            var fill=Paint[(int)k];
            if(!small && k is GroundCover.Weed or GroundCover.Growing or GroundCover.Grass or GroundCover.Pasture)
            {
                dc.DrawEllipse(Leaf,null,new(x+s*.5,y+s*.63),s*.36,s*.26);
                dc.DrawEllipse(fill,null,new(x+s*.3,y+s*.42),s*.25,s*.26);
                dc.DrawEllipse(fill,null,new(x+s*.67,y+s*.34),s*.23,s*.3);
                if(k!=GroundCover.Weed) dc.DrawEllipse(Ivory,null,new(x+s*.55,y+s*.35),s*.14,s*.14);
            }
            else if(!small && k is GroundCover.Stone or GroundCover.Rock or GroundCover.Stump)
            {
                dc.DrawRoundedRectangle(fill,null,new Rect(x,y,s,s),s*.25,s*.25);
                dc.DrawLine(Glint,new(x+s*.25,y+s*.2),new(x+s*.7,y+s*.2));
            }
            else if(!small && k==GroundCover.Branch)
            {
                dc.PushTransform(new RotateTransform(-38,x+s*.5,y+s*.5));
                dc.DrawRoundedRectangle(fill,null,new Rect(x,y+s*.33,s,s*.35),1,1);
                dc.Pop();
            }
            else if(k is GroundCover.Wet or GroundCover.Stone or GroundCover.Weed or GroundCover.Growing)
                dc.DrawEllipse(fill,null,new Point(x+s/2,y+s/2),s*.44,s*.44);
            else if(k is GroundCover.Dry or GroundCover.Branch)
                dc.DrawRectangle(fill,null,new Rect(x,y+s*.32,s,s*.46));
            else dc.DrawRectangle(fill,!small && k==GroundCover.Ripe ? Frame:null,new Rect(x,y,s,s));
        }
    }

    /// <summary>Compõe a imagem do mapa e os alvos pelos quais o usuário pode selecionar os animais.</summary>
    protected override void OnRender(DrawingContext dc)
    {
        targets.Clear();
        if(Step<=0) return;
        var field=Sample?.Field?.Tiles;
        // O terreno é a parte mais cara. Reaproveite o desenho congelado enquanto as células,
        // as camadas e as dimensões permanecerem iguais, mesmo que os animais se movam.
        if(ground==null || painted!=VisibleLayers || dimensions!=RenderSize ||
           field!=tiles && (field==null || tiles==null || !field.AsSpan().SequenceEqual(tiles)))
        {
            tiles=field; painted=VisibleLayers; dimensions=RenderSize;
            ground=new DrawingGroup();
            using (var layer=ground.Open()) DrawTerrain(layer);
            ground.Freeze();
        }
        dc.DrawDrawing(ground);
        if(Sample==null) return;
        if(cell>=0 && !small) dc.DrawRectangle(null,Light,
            new Rect(Project(new(cell%45,cell/45)),new Size(Step,Step)));
        if(Sample.BasketPoint is {} bp && (VisibleLayers&Layers.Basket)!=0)
        {
            var p=Project(bp);
            double r=small?3:9;
            dc.DrawRoundedRectangle(Gold,Frame,new Rect(p.X-r,p.Y-r,2*r,2*r),2,2);
            if(!small) Text(dc,"B",p,12,Brown);
        }
        if(Sample.Player is {} player)
        {
            var p=Project(player);
            double d=small?3:8;
            dc.PushTransform(new RotateTransform(45,p.X,p.Y));
            dc.DrawRectangle(River,Light,new Rect(p.X-d,p.Y-d,d*2,d*2));
            dc.Pop();
            if(!small) Text(dc,"P",p,12,Ivory);
        }
        if ((VisibleLayers&Layers.Animals)==0) return;
        double radius=small?3.2:11;
        foreach(var animal in Sample.Animals)
        {
            if(animal.Point is not {} location) continue;
            var point=Project(location);
            point.X=Math.Clamp(point.X,radius,Math.Max(radius,ActualWidth-radius));
            point.Y=Math.Clamp(point.Y,radius,Math.Max(radius,ActualHeight-radius));
            // Agrupe pelo diâmetro desenhado. A mesma posição em pixels orienta o clique e o marcador.
            int i=targets.FindIndex(t=>(t.At-point).Length<2*radius);
            if(i<0) targets.Add((point,[animal])); else targets[i].Group.Add(animal);
        }
        foreach(var (p,animals) in targets)
        {
            var focus=animals.Find(a=>a.Key==selected);
            var animal=focus??animals[0];
            // A opacidade reduzida e o relógio distinguem a última posição conhecida da leitura atual.
            if(animal.Historical) dc.PushOpacity(.68);
            dc.DrawEllipse(focus!=null?Roof:Pine,focus!=null?Ring:Light,p,radius,radius);
            if(!small)
            {
                Text(dc,animals.Count>1 ? animals.Count.ToString(CultureInfo.InvariantCulture):animal.Icon,p,13,Ivory);
                if(animal.Historical)
                {
                    Point c=new(p.X+9,p.Y-9);
                    dc.DrawEllipse(Ivory,Frame,c,6,6);
                    dc.DrawLine(Frame,c,new(c.X,c.Y-4)); dc.DrawLine(Frame,c,new(c.X+3,c.Y+1));
                }
            }
            if(animal.Historical) dc.Pop();
            if(!small && focus!=null)
            {
                double w=Math.Min(124,Math.Max(52,animal.Name.Length*9+14));
                double x=Math.Clamp(p.X,w/2,Math.Max(w/2,ActualWidth-w/2));
                double y=p.Y<36?p.Y+25:p.Y-25;
                dc.DrawRoundedRectangle(Brown,Light,new Rect(x-w/2,y-10,w,20),5,5);
                Text(dc,animal.Name,new(x,y),12,Ivory);
            }
        }
    }
}
