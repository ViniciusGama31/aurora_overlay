using System.Globalization;

namespace Refarmed.Tools;

/// <summary>Preferências da instalação ao conectar. O launcher pode gravar novas
/// opções que só passarão a valer quando o jogo for reiniciado.</summary>
public sealed record PortOptions
{
    /// <summary>Formato de 24 horas, também usado quando o idioma configurado é japonês.</summary>
    public bool Clock24 { get; init; }
    /// <summary>Exibe minutos individuais ou, quando desativado, intervalos de dez
    /// minutos.</summary>
    public bool ClockMinutes { get; init; }
    /// <summary>Ativa os ajustes de preços, de contratação e de velocidade do relógio do modo
    /// difícil.</summary>
    public bool HardMode { get; init; }
    /// <summary>Permite atravessar plantações e planejar canteiros completos sem abertura para a
    /// muda central.</summary>
    public bool CropWalk { get; init; }
    /// <summary>Opção do port para exibir os dados dos animais de estimação.</summary>
    public bool PetStats { get; init; }
    /// <summary>Permite que o cachorro siga o jogador. A rotina de treino leva essa opção em
    /// conta.</summary>
    public bool DogFollow { get; init; }
    /// <summary>Permite incluir a vila nos passeios a cavalo sugeridos pela Jornada.</summary>
    public bool HorseTown { get; init; }
    /// <summary>Orienta a reserva de lã nos dias que antecedem o festival de ovelhas.</summary>
    public bool FestivalWool { get; init; }
    /// <summary>Indica a devolução de presentes sem ganho. A seleção de destinatários considera o
    /// limite de pontos.</summary>
    public bool GiftBack { get; init; }
    /// <summary>Habilita a verificação da oferta e da entrega da cama de casal.</summary>
    public bool QueenBed { get; init; }
    /// <summary>Preferência do port para mostrar quantidades nas lojas.</summary>
    public bool ShopCount { get; init; }
    /// <summary>Indica que o port permite empilhar itens na mochila.</summary>
    public bool BagStack { get; init; }
    /// <summary>Opção de troca de itens do launcher.</summary>
    public bool SwapItem { get; init; }
    /// <summary>Suprime o alerta do mapa sobre o risco de cães selvagens à noite.</summary>
    public bool NoWildDog { get; init; }
    /// <summary>Registra a configuração de manejo do rebanho pelo sino.</summary>
    public bool BellHerd { get; init; }
    /// <summary>Permite considerar a segunda página da geladeira quando a entrega for
    /// confirmada.</summary>
    public bool BigFridge { get; init; }
    /// <summary>Registra a opção de acesso ao conteúdo do caixote de vendas.</summary>
    public bool ShipOpen { get; init; }
    /// <summary>Registra a opção de estufa ampliada. A grade usada pelo planejador cobre apenas a
    /// área externa.</summary>
    public bool BigGreenhouse { get; init; }
    /// <summary>Indica se a contratação de duendes por período está habilitada.</summary>
    public bool SpriteHire { get; init; }
    /// <summary>Multiplicador de velocidade dos duendes, limitado de 1 a 6 na leitura.</summary>
    public int SpriteSpeed { get; init; } = 3;
    /// <summary>Nível configurado para os duendes, limitado de 1 a 5 na leitura.</summary>
    public int SpriteSkill { get; init; } = 5;
    /// <summary>Custo em G por duende para sete dias, conforme a dificuldade.</summary>
    public int SpriteWeekCost => HardMode ? 1000 : 200;
    /// <summary>Custo em G por duende para trinta dias, conforme a dificuldade.</summary>
    public int SpriteMonthCost => HardMode ? 1500 : 450;
    /// <summary>Velocidade em porcentagem antes do ajuste de dificuldade. O padrão é
    /// 100.</summary>
    public int ClockSpeed { get; init; } = 100;
    /// <summary>Aviso sobre a leitura do arquivo ou sobre chaves que receberam valores
    /// padrão.</summary>
    public string Warning { get; init; } = "";
    /// <summary>Data de modificação do arquivo em UTC, quando disponível.</summary>
    public DateTime? IniStamp { get; init; }
    /// <summary>Indica se a leitura das opções permite aplicar a tabela de preços sem recorrer a
    /// uma estimativa.</summary>
    public bool PriceKnown { get; init; } = true;
    /// <summary>Velocidade nominal relativa ao relógio padrão. O modo difícil aplica o fator adicional depois
    /// da configuração do launcher.</summary>
    public double ClockRate => ClockSpeed / 100d * (HardMode ? 1.25 : 1);
    /// <summary>Compara os valores ignorando a data do arquivo. O launcher também regrava o INI
    /// ao alternar cheats em tempo real.</summary>
    public bool ChangedSinceConnection(PortOptions saved) => this != (saved with { IniStamp=IniStamp });

    /// <summary>Aplica a regra de compra de <c>runtime/hard.c</c> por unidade. No modo difícil,
    /// o acréscimo é a metade inteira do valor e o preço não supera 32.767 G.</summary>
    public int Buy(int value) => !HardMode || value <= 0 ? value :
        (int)Math.Min(short.MaxValue, value + (long)value / 2);
    /// <summary>Calcula o preço unitário de venda com o arredondamento do port e piso de um G para produtos
    /// de valor positivo. Multiplique pela quantidade somente após o arredondamento.</summary>
    public int Sell(int value) => !HardMode || value <= 0 ? value :
        (int)Math.Max(1L, (long)value * 7 / 10);

    /// <summary>Lê as preferências salvas na pasta do executável. Se o arquivo não puder ser lido, a
    /// interface sinaliza preços incertos.</summary>
    public static PortOptions Load(string port)
    {
        string path = Path.Combine(port, "hmbtn.ini");
        try
        {
            if (!File.Exists(path)) return new() { Warning = "Sem hmbtn.ini. Valores padrão estimados.", PriceKnown = false };
            var stamp = File.GetLastWriteTimeUtc(path);
            return Parse(File.ReadLines(path)) with { IniStamp = stamp };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new() { Warning = "Configurações indisponíveis. Confira o launcher.", PriceKnown = false };
        }
    }

    /// <summary>Converte as opções relevantes para a Jornada. O último valor de cada chave prevalece e
    /// entradas inválidas geram avisos.</summary>
    public static PortOptions Parse(IEnumerable<string> lines)
    {
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in lines)
        {
            var line = raw.Split(['#', ';'], 2)[0].Trim();
            int separator = line.IndexOf('=');
            if (separator > 0) entries[line[..separator].Trim()] = line[(separator+1)..].Trim();
        }
        var invalid = new List<string>();
        int Number(string key, int fallback = 0)
        {
            if (!entries.TryGetValue(key, out var text)) return fallback;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) &&
                (key != "clockspeed" || value is > 0 and <= 400)) return value;
            invalid.Add(key);
            return fallback;
        }
        // O formato do port aceita inteiros nas opções lógicas. Zero desliga a opção.
        bool On(string key) => Number(key) != 0;
        return new PortOptions
        {
            Clock24 = On("clock24") || string.Equals(entries.GetValueOrDefault("game_lang"), "ja", StringComparison.OrdinalIgnoreCase),
            ClockMinutes = On("clockminutes"), ClockSpeed = Number("clockspeed", 100), HardMode = On("hardmode"),
            CropWalk = On("cropwalk"), PetStats = On("petstats"), DogFollow = On("dogfollow"),
            HorseTown = On("horsetown"), FestivalWool = On("festivalwool"), GiftBack = On("giftback"),
            QueenBed = On("queenbed"), ShopCount = On("shopcount"), BagStack = On("bagstack"),
            SwapItem = On("swapitem"), NoWildDog = On("nowilddog"), BellHerd = On("bellherd"),
            BigFridge = On("bigfridge"), ShipOpen = On("shipopen"), BigGreenhouse = On("biggreenhouse"),
            SpriteHire = On("spritehire"), SpriteSpeed = Math.Clamp(Number("spritespeed",3),1,6),
            SpriteSkill = Math.Clamp(Number("spriteskill",5),1,5),
            PriceKnown = !invalid.Contains("hardmode"),
            Warning = invalid.Count == 0 ? "" : "Confira no launcher · " + string.Join(", ", invalid)
        };
    }
}
