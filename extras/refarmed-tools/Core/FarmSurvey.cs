using System.Buffers.Binary;
using System.Text;

namespace Refarmed.Tools;

/// <summary>Distingue solo, lavoura e obstáculos para o mapa. Uma célula desconhecida não conta como espaço
/// livre.</summary>
public enum GroundCover : byte
{
    /// <summary>Ocupação incerta. Não reservar a célula para plantio automático.</summary>
    Unknown,
    /// <summary>Terra livre, arada ou já regada, sem um cultivo ocupando o espaço.</summary>
    Free,
    /// <summary>Plantação pendente de rega, segundo a mesma regra usada pelo contador.</summary>
    Dry,
    /// <summary>Cultivo já regado e sem colheita disponível.</summary>
    Wet,
    /// <summary>Planta sem indicação de rega ou colheita imediata.</summary>
    Growing,
    /// <summary>Cultivo pronto para colher, independentemente da umidade do solo.</summary>
    Ripe,
    /// <summary>Pasto em crescimento ou sem confirmação do estágio de corte.</summary>
    Grass,
    /// <summary>Pasto que já alcançou o estágio de corte.</summary>
    Pasture,
    /// <summary>Erva daninha ocupando o espaço.</summary>
    Weed,
    /// <summary>Galho individual encontrado no terreno.</summary>
    Branch,
    /// <summary>Pedra pequena, identificada como um único objeto.</summary>
    Stone,
    /// <summary>Parte da área ocupada por uma rocha grande.</summary>
    Rock,
    /// <summary>Célula pertencente a um toco de árvore.</summary>
    Stump,
    /// <summary>Trecho de cerca em bom estado.</summary>
    Fence,
    /// <summary>Trecho de cerca deteriorado, distinguido da cerca intacta.</summary>
    WornFence
}

/// <summary>Mantém o identificador do item e o estágio original junto da classificação apresentada ao
/// jogador.</summary>
public sealed record SurveyTile(int Item, int Stage, GroundCover Cover)
{
    /// <summary>Rótulos das sementes desde 0x22 até o pasto, na ordem dos IDs do
    /// terreno.</summary>
    public static readonly string[] Crops =
    [
        "Nabo","Batata","Pepino","Morango","Repolho","Tomate","Milho","Cebola","Abóbora","Abacaxi",
        "Berinjela","Cenoura","Batata-doce","Espinafre","Pimentão","Moondrop","Pink Cat","Magic Red","Toy Flower","Orange Cup","Pasto"
    ];
    /// <summary>Detalhe da célula selecionada, priorizando a próxima ação sobre o estágio
    /// numérico.</summary>
    public string Description => Cover switch
    {
        GroundCover.Free => Item == 0x167 ? "Terra livre" : Item == 0x169 ? "Arado e regado" : "Arado",
        GroundCover.Stone => "Pedra", GroundCover.Branch => "Galho", GroundCover.Weed => "Erva daninha",
        GroundCover.Rock => "Rocha grande", GroundCover.Stump => "Toco",
        GroundCover.Fence => "Cerca", GroundCover.WornFence => "Cerca deteriorada",
        GroundCover.Grass => "Pasto · crescendo", GroundCover.Pasture => "Pasto · pronto para corte",
        GroundCover.Unknown => "Ocupação não confirmada",
        _ => (Item is >= 0x22 and <= 0x36 ? Crops[Item - 0x22] : Item==0x178 ? "Magic Red azul" : "Magic Red vermelha") +
            " · " + (Cover switch { GroundCover.Dry => "regar", GroundCover.Wet => "regado",
                GroundCover.Ripe => "colher", _ => "crescendo" }) + $" · estágio {Stage}"
    };

    // Em GF_FARM/field, cada uma das quatro partes da rocha ou do toco ocupa uma célula.
    /// <summary>Combina estado do solo, estágio e regras de colheita. Pasto e obstáculos usam representação
    /// própria.</summary>
    public static GroundCover Classify(int item, int ground, FarmTile crop, int stage, int grassReady) => item switch
    {
        >= 0x167 and <= 0x169 when ground is >= 0x167 and <= 0x169 => GroundCover.Free,
        0x3a => GroundCover.Stone, 0x3e => GroundCover.Branch, 0x40 => GroundCover.Weed,
        0x3b or 0x3c or >= 0x16c and <= 0x171 => GroundCover.Rock,
        0x3d or >= 0x172 and <= 0x174 => GroundCover.Stump,
        0x3f => GroundCover.Fence, 0x175 => GroundCover.WornFence,
        0x36 => grassReady > 0 && stage >= grassReady ? GroundCover.Pasture : GroundCover.Grass,
        >= 0x22 and <= 0x35 or 0x178 or 0x179 =>
            (crop & FarmTile.Ready) != 0 ? GroundCover.Ripe : (crop & FarmTile.Dry) != 0 ? GroundCover.Dry :
            (crop & FarmTile.Watered) != 0 ? GroundCover.Wet : GroundCover.Growing,
        _ => GroundCover.Unknown
    };
}

/// <summary>Retrato dos canteiros externos com os totais e o minuto da observação.</summary>
public sealed record SurveyField(SurveyTile[] Tiles, FarmOverlay Counts, int Minute)
{
    /// <summary>Reaproveita os contadores de rega e colheita do painel ao acrescentar as camadas de terreno e
    /// objetos.</summary>
    public static SurveyField Decode(byte[] field, byte[] items, byte[] growth, bool winter, int minute)
    {
        var counts = FarmOverlay.Decode(field, items, growth, winter);
        // O pasto é cortado, não colhido como um legume. Um ciclo desconhecido não confirma que está
        // pronto.
        int index = items[0x36 * FarmOverlay.ItemSize + 3];
        int grass = index < FarmOverlay.GrowthCount ? BinaryPrimitives.ReadUInt16LittleEndian(growth.AsSpan(index * FarmOverlay.GrowthSize + 2)) : -1;
        var tiles = new SurveyTile[counts.Tiles.Length];
        for (int i = 0; i < tiles.Length; ++i)
        {
            var span = field.AsSpan(i * OutdoorWatering.TileSize);
            int item = BinaryPrimitives.ReadUInt16LittleEndian(span);
            int ground = BinaryPrimitives.ReadUInt16LittleEndian(span[2..]);
            tiles[i] = new(item,span[4],SurveyTile.Classify(item,ground,counts.Tiles[i],span[4],grass));
        }
        return new(tiles,counts,minute);
    }
}

/// <summary>Posição contínua relativa à grade de plantio. Os animais podem circular além das bordas da
/// lavoura.</summary>
public readonly record struct FarmPoint(double X, double Y)
{
    /// <summary>Converte X/Z em coluna e linha, invertendo Z. Os centros distam 400 unidades em
    /// <c>GF_FARM_800D7EF8</c> e <c>field.h</c>. O divisor 399 do teste de colisão não se aplica
    /// ao desenho contínuo.</summary>
    public static FarmPoint FromWorld(int x, int z) => new((x + 4400.0) / 400, (1600.0 - z) / 400);
    /// <summary>Filtra posições extremas sem cortar os caminhos em volta da grade.</summary>
    public bool Plausible => X is > -22 and < 60 && Y is > -23 and < 42;
}

/// <summary>Agrupa as variações de idade de cada espécie sob a mesma legenda do mapa.</summary>
public enum FarmSpecies
{
    /// <summary>Cachorro da fazenda, acompanhado mesmo fora da área de cultivo.</summary>
    Dog,
    /// <summary>Cavalo, cuja posição pode acompanhar o deslocamento do jogador montado.</summary>
    Horse,
    /// <summary>Ave associada ao grupo de criação do galinheiro.</summary>
    Hen,
    /// <summary>Bovino identificado entre os registros compartilhados do celeiro.</summary>
    Cow,
    /// <summary>Ovino com indicadores próprios de lã e tosquia.</summary>
    Sheep
}
/// <summary>Informações de um animal individual. Uma posição histórica deve conservar o horário em que foi
/// observada.</summary>
public sealed record FarmResident(string Key, string Name, FarmSpecies Species, string Kind, int Area,
    int Affection, string Details, string? Pending, string Location, FarmPoint? Point, int? ObservedAt,
    bool Historical = false)
{
    /// <summary>Para uma posição reaproveitada, informa a hora da observação original.</summary>
    public string Where => Historical && ObservedAt is int at ? $"Última posição · {at/60:00}:{at%60:00}" : Location;
    /// <summary>Inicial em português usada na legenda compacta das espécies.</summary>
    public string Icon => Species switch { FarmSpecies.Dog=>"D", FarmSpecies.Horse=>"C", FarmSpecies.Hen=>"G",
        FarmSpecies.Cow=>"V", _=>"O" };
}

/// <summary>Panorama de uma leitura, incluindo referências externas e cuidados que se aplicam a cada
/// animal.</summary>
public sealed record FarmSurvey(string Identity, int Date, int Minute, int Area, FarmPoint? Player,
    SurveyField? Field, IReadOnlyList<FarmResident> Animals, string Basket, FarmPoint? BasketPoint, int Tomorrow)
{
    /// <summary>Indica se o jogador está no cenário externo da fazenda.</summary>
    public bool InField => Area == 1;
    /// <summary>Número de animais com posição externa confirmada na leitura atual.</summary>
    public int Outside => Animals.Count(a=>a.Point!=null && !a.Historical);
    /// <summary>Número de posições herdadas de uma leitura anterior no mesmo dia.</summary>
    public int LastSeen => Animals.Count(a=>a.Historical);
}

/// <summary>Conserva a última localização conhecida enquanto a identidade, o dia e a sequência temporal forem
/// compatíveis.</summary>
public sealed class FarmTrail
{
    /// <summary>Última leitura publicada, incluindo as posições identificadas como
    /// históricas.</summary>
    public FarmSurvey? Current { get; private set; }
    /// <summary>Descarta a referência da sessão anterior para impedir que posições atravessem
    /// reconexões.</summary>
    public void Reset() => Current = null;
    /// <summary>Ordena a madrugada depois das 23h59. O dia de trabalho da fazenda começa às
    /// 06h.</summary>
    public static int Order(int minute) => minute < 360 ? minute + 1440 : minute;
    /// <summary>Só permite reutilizar posições da mesma identidade e data, sem retrocesso do
    /// relógio de trabalho.</summary>
    public bool SameDay(string id, int date, int minute) => Current is {} old && old.Identity == id &&
        old.Date == date && Order(minute) >= Order(old.Minute);
    /// <summary>Atualiza o mapa e, se necessário, recupera apenas a posição externa anterior. Os cuidados
    /// sempre vêm da leitura atual.</summary>
    public FarmSurvey Publish(FarmSurvey live)
    {
        if (SameDay(live.Identity,live.Date,live.Minute) && Current is {} prior)
        {
            var animals = live.Animals.Select(a =>
            {
                if (a.Area!=1 || a.Point!=null || a.Location!="Área externa") return a;
                var old=prior.Animals.FirstOrDefault(p=>p.Key==a.Key && p.Point.HasValue);
                return old==null ? a : a with { Point=old.Point, ObservedAt=old.ObservedAt, Historical=true };
            }).ToArray();
            // Ao sair da área, mantenha o terreno observado. Se a leitura falhar dentro dela, exponha a
            // ausência.
            live=live with { Animals=animals, Field=live.Field ?? (live.InField ? null : prior.Field) };
        }
        return Current=live;
    }
}

/// <summary>Interpreta registros da fazenda sem guardar referências aos buffers da sessão.</summary>
public static class FarmSurveyReader
{
    /// <summary>Lê campos de identificação e contadores de 16 bits sem sinal, a partir do
    /// deslocamento em bytes.</summary>
    private static int Word(ReadOnlySpan<byte> a,int p) => BinaryPrimitives.ReadUInt16LittleEndian(a[p..]);
    /// <summary>Lê 32 bits com sinal para conservar coordenadas negativas e os indicadores completos
    /// do animal.</summary>
    private static int Int(ReadOnlySpan<byte> a,int p) => BinaryPrimitives.ReadInt32LittleEndian(a[p..]);
    /// <summary>Converte o nome armazenado pelo jogo em texto para a lista do mapa.</summary>
    private static string DecodeName(ReadOnlySpan<byte> data)
    {
        // Cada glifo usa duas posições de byte na codificação do jogo. 0xFFFF termina o nome antes do
        // campo de afeição.
        var name=new StringBuilder(8);
        for(int i=4;i<22;i+=2)
        {
            int v=Word(data,i);
            if(v==65535) break;
            name.Append(v switch
            {
                <26 => (char)('A'+v), >=32 and <58 => (char)('a'+v-32), >=64 and <74 => (char)('0'+v-64),
                0xffd=>' ', 0x1a=>'Â',0x1c=>'Ã',0x1d=>'Õ',0x57=>'É',
                >=0x3a and <=0x3f => "áàâãéê"[v-0x3a], >=0x4a and <=0x4f => "íóôõúç"[v-0x4a],
                >=0x59 and <=0x5f => "ÁÓÇÊÍÚÔ"[v-0x59], _=>'·'
            });
        }
        return name.ToString().Trim();
    }

    // Estrutura usada por animalmarks, petstats e pelo sino. Leia a posição do animal, não o destino do movimento.
    /// <summary>Devolve um animal reconhecido com seus cuidados pendentes. Registros incompletos ou
    /// incompatíveis ficam fora do mapa.</summary>
    public static FarmResident? ReadAnimal(ReadOnlySpan<byte> a,int slot,int playerArea,int minute,
        bool riding,bool feeder,bool protectWool)
    {
        if (a.Length<180) return null;
        int kind=Word(a,0), flags=Int(a,52), area=Word(a,48), affection=Word(a,22);
        if (affection>255 || (flags & 0x02000300)!=0) return null;
        (FarmSpecies species,string label) = kind switch {
            0x106=>(FarmSpecies.Dog,"Cachorro"),0x107=>(FarmSpecies.Dog,"Filhote"),
            0x15e=>(FarmSpecies.Horse,"Potro"),0x15f=>(FarmSpecies.Horse,"Cavalo"),
            0x109=>(FarmSpecies.Hen,"Galinha"),0x10a=>(FarmSpecies.Hen,"Pintinho"),
            0x160=>(FarmSpecies.Cow,"Bezerro"),0x161=>(FarmSpecies.Cow,"Novilha"),0x162=>(FarmSpecies.Cow,"Vaca"),
            0x164=>(FarmSpecies.Sheep,"Cordeiro"),0x165=>(FarmSpecies.Sheep,"Ovelha"),
            _=>(FarmSpecies.Dog,"") };
        if(label.Length==0 || (species is FarmSpecies.Cow or FarmSpecies.Sheep && a.Length<184)) return null;
        string name=DecodeName(a);
        if (string.IsNullOrEmpty(name)) name=label+" "+(slot+1);
        // ACTOR_FLAG_HELD independe da tarefa 7. O cachorro pode estar buscando a bola.
        bool held=(flags & 0x20000)!=0;
        bool mounted=species==FarmSpecies.Horse && riding;
        bool hidden=(flags&0x400)!=0;
        string location=held ? "No colo" : mounted ? "Com você · montado" : hidden ? "Em evento" : area switch
        {
            1=>"Área externa",2=>"Casa",3=>"Estábulo",4=>"Galinheiro",5=>"Celeiro",6=>"Estufa",
            _=> OutsidePlace(area)
        };
        // Fora da fazenda, o ator ainda pode ter coordenadas antigas. Só publique a posição quando o cenário
        // externo estiver ativo.
        var pt=FarmPoint.FromWorld(Int(a,56)+150,Int(a,64)-150);
        bool observed=playerArea==1 && area==1 && !held && !mounted && !hidden && pt.Plausible;
        var todo=new List<string>();
        var details=new List<string>();
        bool Flag(int bit) => (flags&bit)!=0;
        if (species is FarmSpecies.Dog or FarmSpecies.Horse)
        {
            int training=Word(a,172);
            if(training<=255) details.Add((species==FarmSpecies.Horse?"Resistência ":"Treino ")+$"{training}/255");
            if (species==FarmSpecies.Dog)
            {
                details.Add(Flag(32)?"Treinou hoje":"Sem treino hoje");
                if (!Flag(6)) todo.Add("dar carinho");
                if (!Flag(32) && kind==0x106) todo.Add("treinar");
            }
            else if (!Flag(4)) todo.Add("escovar");
        }
        else
        {
            // Alimento no comedouro é uma reserva. Só o indicador do animal confirma que ele já comeu.
            int age=Word(a,26),sick=Word(a,174);
            if(age<99) details.Add($"{age} {(age==1?"ano":"anos")}");
            if(sick>0) todo.Add("verificar doença");
            details.Add(sick>0 ? "Doente" : "Sem doença indicada");
            if (Flag(1)) details.Add("Alimentado");
            else if(feeder) details.Add("Comedouro reservado");
            else if(kind!=0x10a) todo.Add("conferir alimento");
            if(species!=FarmSpecies.Hen)
            {
                if(!Flag(2)) todo.Add("conversar");
                if(!Flag(4)) todo.Add("escovar");
                int pregnancy=Word(a,178);
                if(pregnancy>0) details.Add(pregnancy<=21 ? $"Gestação · faltam {21-pregnancy} dia(s)" : "Gestação");
                else if (sick==0 && kind==0x162 && Flag(0x10) && affection>1)
                {
                    if(Flag(8)) details.Add("Ordenhada"); else todo.Add("ordenhar");
                }
                else if(kind==0x165)
                {
                    if(Flag(8)) details.Add("Tosquiada");
                    else if(Word(a,180)>=7 && sick==0)
                    {
                        if(protectWool) details.Add("Reservar lã para o festival");
                        else todo.Add("tosquiar");
                    }
                    else details.Add("Lã em crescimento");
                }
            }
        }
        if(Flag(64)) details.Add("Campeão");
        // O mesmo espaço pode receber outro animal. A chave composta evita herdar a posição do ocupante
        // anterior.
        string key=$"{species}/{slot}/{name}/{Word(a,28)}/{Word(a,30)}";
        return new(key,name,species,label,area,affection,string.Join(" · ",details),
            todo.Count>0 ? string.Join(", ",todo) : null,location,observed?pt:null,observed?minute:null);
    }

    /// <summary>Mantém o código de área quando não há um local conhecido no mapa da
    /// fazenda.</summary>
    public static string OutsidePlace(int area) => area switch
    {
        0 => "Sem localização", _ => $"Fora da fazenda · área {area}"
    };
}
