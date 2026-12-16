namespace CryptoSignals.Core;

/// <summary>Rounding helpers so results read cleanly without destroying precision on low-priced assets.</summary>
public static class Precision
{
    /// <summary>
    /// Round to a number of significant digits. A $0.00001234 token keeps its digits; a $97,000 price
    /// is not padded with 20 decimal places of division noise.
    /// </summary>
    public static decimal Significant(decimal value, int digits = 8)
    {
        if (value == 0m) return 0m;
        var magnitude = (int)Math.Floor(Math.Log10((double)Math.Abs(value)));
        var decimals = Math.Clamp(digits - 1 - magnitude, 0, 20);
        return Normalize(Math.Round(value, decimals, MidpointRounding.AwayFromZero));
    }

    public static decimal? Significant(decimal? value, int digits = 8) =>
        value is { } v ? Significant(v, digits) : null;

    /// <summary>Round a percentage, ratio or score to two decimal places.</summary>
    public static decimal? Pct(decimal? value) =>
        value is { } v ? Normalize(Math.Round(v, 2, MidpointRounding.AwayFromZero)) : null;

    /// <summary>Drop trailing zeros (decimal keeps its scale: 65.480 stays 65.480 unless normalised).</summary>
    public static decimal Normalize(decimal value) => value / 1.0000000000000000000000000000m;
}
