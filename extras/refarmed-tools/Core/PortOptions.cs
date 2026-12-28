using System.Globalization;

namespace Refarmed.Tools;

/// <summary>Preferências da instalação ao conectar. O launcher pode gravar novas
/// opções que só passarão a valer quando o jogo for reiniciado.</summary>
public sealed record PortOptions
{
    public bool Clock24 { get; init; }
    public bool ClockMinutes { get; init; }
    public bool HardMode { get; init; }
    public bool CropWalk { get; init; }
    public bool PetStats { get; init; }
    public bool DogFollow { get; init; }
    public bool HorseTown { get; init; }
    public bool FestivalWool { get; init; }
    public bool GiftBack { get; init; }
    public bool QueenBed { get; init; }
    public bool ShopCount { get; init; }
    public bool BagStack { get; init; }
    public bool SwapItem { get; init; }
    public bool NoWildDog { get; init; }
    public bool BellHerd { get; init; }
    public bool BigFridge { get; init; }
    public bool ShipOpen { get; init; }
    public bool BigGreenhouse { get; init; }
    public bool SpriteHire { get; init; }
    public int SpriteSpeed { get; init; } = 3;
    public int SpriteSkill { get; init; } = 5;
    public int SpriteWeekCost => HardMode ? 1000 : 200;
    public int SpriteMonthCost => HardMode ? 1500 : 450;
    public int ClockSpeed { get; init; } = 100;
    public string Warning { get; init; } = "";
    public DateTime? IniStamp { get; init; }
    public bool PriceKnown { get; init; } = true;
    /// <summary>Velocidade nominal relativa ao relógio padrão. O modo difícil aplica o fator adicional depois
    /// da configuração do launcher.</summary>
    public double ClockRate => ClockSpeed / 100d * (HardMode ? 1.25 : 1);
    // O launcher também regrava o arquivo ao alternar cheats em tempo real.
    // A mudança de data, sozinha, não significa que o jogo precisa reiniciar.
    public bool ChangedSinceConnection(PortOptions saved) => this != (saved with { IniStamp=IniStamp });

    // runtime/hard.c. A regra de venda é unitária, antes da multiplicação pela pilha.
    public int Buy(int value) => !HardMode || value <= 0 ? value :
        (int)Math.Min(short.MaxValue, value + (long)value / 2);
    /// <summary>Calcula o preço unitário de venda com o arredondamento do port e piso de um G para produtos
    /// de valor positivo.</summary>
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
