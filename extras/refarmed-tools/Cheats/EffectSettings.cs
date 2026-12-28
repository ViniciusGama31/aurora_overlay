namespace Refarmed.Tools.Cheats;

/// <summary>Conjunto de previsões que o efeito de proteção contra tempestades deve substituir.</summary>
[Flags]
internal enum Storms { Hurricane = 1, Blizzard = 2, Both = 3 }

/// <summary>
/// Parâmetros persistíveis dos efeitos. O estado ligado pertence à sessão e não é parte da configuração.
/// </summary>
internal sealed record EffectSettings(uint? ClockMinute = null, uint Materials = 999, uint Water = 100, Storms Storms = Storms.Both)
{
    /// <summary>Confere se a previsão lida corresponde a um dos eventos climáticos selecionados.</summary>
    internal bool AvoidStorm(uint forecast) => forecast == 3 && Storms.HasFlag(Storms.Hurricane) ||
        forecast == 4 && Storms.HasFlag(Storms.Blizzard);
    internal bool Valid => ClockMinute is null or < 1440 && Materials <= 999 && Water <= LiveCheats.WaterFull &&
        (int)Storms is >= 1 and <= 3;

    internal static readonly int[] MaterialAddresses = [0x70D38, 0x70D3A, 0x70D3E, 0x70D40];

    /// <summary>Identifica o efeito que voltaria a sobrescrever o campo depois de uma edição pontual.</summary>
    internal static Effect Conflict(Field field)
    {
        if (field.Rule == LiveRule.Water)
            return Effect.Water;
        if (field.Rule != LiveRule.None && field.Rule != LiveRule.Clock)
            return Effect.None;
        if (MaterialAddresses.Contains(field.Address))
            return Effect.Materials;
        return field.Address switch
        {
            Catalog.Stamina or Catalog.Fatigue => Effect.Stamina,
            Catalog.Time or Catalog.Hour => Effect.Clock,
            Catalog.Bag => Effect.Bag,
            Catalog.Weather => Effect.Weather,
            >= 0x71A40 and <= 0x71A48 => Effect.Tools,
            _ => Effect.None
        };
    }
}
