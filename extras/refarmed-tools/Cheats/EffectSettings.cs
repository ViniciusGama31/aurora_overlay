namespace Refarmed.Tools.Cheats;

/// <summary>Conjunto de previsões que o efeito de proteção contra tempestades deve substituir.</summary>
[Flags]
internal enum Storms
{
    /// <summary>Evita a previsão de furacão.</summary>
    Hurricane = 1,
    /// <summary>Evita a previsão de nevasca.</summary>
    Blizzard = 2,
    /// <summary>Protege contra os dois tipos de tempestade sem excluir chuva ou neve comum.</summary>
    Both = 3
}

/// <summary>
/// Parâmetros persistíveis dos efeitos. O estado ligado pertence à sessão e não é parte da configuração.
/// </summary>
/// <param name="ClockMinute">Minutos desde a meia-noite. Nulo mantém o horário capturado na ativação.</param>
/// <param name="Materials">Quantidade a manter em cada recurso monitorado.</param>
/// <param name="Water">Carga desejada para regadores reconhecidos.</param>
/// <param name="Storms">Tipos de tempestade a evitar quando a proteção está ativa.</param>
internal sealed record EffectSettings(uint? ClockMinute = null, uint Materials = 999, uint Water = 100, Storms Storms = Storms.Both)
{
    /// <summary>Confere se a previsão lida corresponde a um dos eventos climáticos selecionados.</summary>
    internal bool AvoidStorm(uint forecast) => forecast == 3 && Storms.HasFlag(Storms.Hurricane) ||
        forecast == 4 && Storms.HasFlag(Storms.Blizzard);
    /// <summary>Rejeita preferências fora dos limites do jogo antes de usá-las em um efeito contínuo.</summary>
    internal bool Valid => ClockMinute is null or < 1440 && Materials <= 999 && Water <= LiveCheats.WaterFull &&
        (int)Storms is >= 1 and <= 3;

    /// <summary>Campos mantidos em conjunto pelo efeito de materiais e considerados na resolução de conflitos.</summary>
    internal static readonly int[] MaterialAddresses = [0x70D38, 0x70D3A, 0x70D3E, 0x70D40];

    /// <summary>Identifica o efeito que voltaria a sobrescrever o campo depois de uma edição pontual.</summary>
    internal static Effect Conflict(Field field)
    {
        // A regra de carga distingue o regador de outras ferramentas na mesma posição.
        // Verifique-a antes de classificar os campos genéricos por endereço.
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
