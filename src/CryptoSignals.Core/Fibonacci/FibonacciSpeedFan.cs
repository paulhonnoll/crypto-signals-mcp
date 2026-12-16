namespace CryptoSignals.Core.Fibonacci;

/// <summary>One fan ray: the Fibonacci ratio it was drawn through and its price level on the latest bar.</summary>
public sealed record FanRay(decimal Ratio, decimal ValueNow);

/// <summary>
/// A Fibonacci speed resistance fan for the most recent up-swing, evaluated on the latest bar.
/// </summary>
public sealed record FanResult(
    DateOnly SwingLowDate,
    decimal SwingLow,
    DateOnly SwingHighDate,
    decimal SwingHigh,
    DateOnly AsOf,
    decimal Close,
    IReadOnlyList<FanRay> Rays,
    FanRay? NearestSupport,
    FanRay? NearestResistance)
{
    public decimal SwingSize => SwingHigh - SwingLow;
}

/// <summary>
/// Fibonacci speed resistance fan for an up-move. Rays start at the swing low and pass through the points at
/// 38.2%, 50% and 61.8% of the swing's height, measured on the swing-high bar, then extend forward in time.
/// After a rally the rays act as rising support: a pullback to the nearest ray under price is a common entry,
/// and losing the lowest ray suggests the move is over.
/// </summary>
public static class FibonacciSpeedFan
{
    public static readonly IReadOnlyList<decimal> DefaultRatios = [0.382m, 0.5m, 0.618m];

    /// <summary>
    /// Build the fan from the most recent up-swing in <paramref name="candles"/>: the lowest low in the series,
    /// then the highest high after it. Returns null when the series has no up-swing at least
    /// <paramref name="minSwingBars"/> bars long.
    /// </summary>
    public static FanResult? Build(IReadOnlyList<Candle> candles, IReadOnlyList<decimal>? ratios = null, int minSwingBars = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minSwingBars, 1);
        ratios ??= DefaultRatios;
        if (candles.Count < minSwingBars + 2) return null;

        var lowIdx = 0;
        for (var i = 1; i < candles.Count; i++)
            if (candles[i].Low < candles[lowIdx].Low) lowIdx = i;
        if (lowIdx >= candles.Count - 1) return null;

        var highIdx = lowIdx + 1;
        for (var i = lowIdx + 1; i < candles.Count; i++)
            if (candles[i].High > candles[highIdx].High) highIdx = i;
        if (highIdx - lowIdx < minSwingBars) return null;

        var low = candles[lowIdx].Low;
        var high = candles[highIdx].High;
        if (high <= low) return null;

        var span = high - low;
        var barsToHigh = highIdx - lowIdx;
        var barsToNow = candles.Count - 1 - lowIdx;

        var rays = ratios
            .Order()
            .Select(r => new FanRay(r, Precision.Significant(low + span * r / barsToHigh * barsToNow)))
            .ToList();

        var close = candles[^1].Close;
        return new FanResult(
            SwingLowDate: candles[lowIdx].Date,
            SwingLow: low,
            SwingHighDate: candles[highIdx].Date,
            SwingHigh: high,
            AsOf: candles[^1].Date,
            Close: close,
            Rays: rays,
            NearestSupport: rays.Where(r => r.ValueNow < close).MaxBy(r => r.ValueNow),
            NearestResistance: rays.Where(r => r.ValueNow > close).MinBy(r => r.ValueNow));
    }
}
