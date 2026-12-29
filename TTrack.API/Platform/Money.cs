namespace TTrack.API.Platform;

/// <summary>The only rounding helper (docs/database/DECIMAL-PRECISION.md): 2 places, half away from zero, once, before save.</summary>
public static class Money
{
    /// <summary>Largest amount accepted from a person; keeps sums far inside decimal(19,4).</summary>
    public const decimal Max = 999_999_999_999m;

    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
