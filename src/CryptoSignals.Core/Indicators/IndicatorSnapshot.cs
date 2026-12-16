namespace CryptoSignals.Core.Indicators;

/// <summary>
/// Point-in-time technical picture of one asset, as of its latest daily candle.
/// Percent fields are percentages (12.5 = 12.5%). Null means "not enough history".
/// </summary>
public sealed record IndicatorSnapshot(
    string Symbol,
    DateOnly AsOf,
    int CandleCount,
    decimal Close,
    decimal? Sma50,
    decimal? Sma200,
    decimal? Ema20,
    decimal? Ema50,
    decimal? Rsi14,
    decimal? Atr14,
    decimal? AtrPercent,
    decimal? Volatility30D,
    decimal? Momentum7D,
    decimal? Momentum30D,
    decimal? Momentum90D,
    decimal? High20D,
    decimal? High50D,
    bool Breakout20D,
    bool Breakout50D,
    decimal? RelativeStrengthVsBenchmark30D,
    decimal? AvgDollarVolume30D);

public static class IndicatorCalculator
{
    /// <summary>Daily history needed for every field to be populated (SMA200 plus one bar).</summary>
    public const int RecommendedHistoryDays = 201;

    /// <summary>
    /// Compute an <see cref="IndicatorSnapshot"/> for <paramref name="candles"/>.
    /// </summary>
    /// <param name="benchmark">Benchmark (e.g. BTC) candles for relative strength. Candles dated after the asset's latest candle are ignored
    /// so both returns cover the same window.</param>
    public static IndicatorSnapshot Calculate(string symbol, IReadOnlyList<Candle> candles, IReadOnlyList<Candle>? benchmark = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (candles.Count == 0)
            throw new ArgumentException("At least one candle is required.", nameof(candles));

        var closes = candles.Select(c => c.Close).ToArray();
        var highs = candles.Select(c => c.High).ToArray();
        var last = candles[^1];

        var high20 = TechnicalIndicators.HighestPrior(highs, 20);
        var high50 = TechnicalIndicators.HighestPrior(highs, 50);
        var atr = TechnicalIndicators.Atr(candles, 14);

        decimal? relativeStrength = null;
        if (benchmark is { Count: > 0 })
        {
            var benchCloses = benchmark.Where(c => c.Date <= last.Date).Select(c => c.Close).ToArray();
            relativeStrength = TechnicalIndicators.RelativeStrength(closes, benchCloses, 30);
        }

        return new IndicatorSnapshot(
            Symbol: symbol,
            AsOf: last.Date,
            CandleCount: candles.Count,
            Close: Precision.Significant(last.Close),
            Sma50: Precision.Significant(TechnicalIndicators.Sma(closes, 50)),
            Sma200: Precision.Significant(TechnicalIndicators.Sma(closes, 200)),
            Ema20: Precision.Significant(TechnicalIndicators.Ema(closes, 20)),
            Ema50: Precision.Significant(TechnicalIndicators.Ema(closes, 50)),
            Rsi14: Precision.Pct(TechnicalIndicators.Rsi(closes, 14)),
            Atr14: Precision.Significant(atr),
            AtrPercent: last.Close > 0 && atr is { } a ? Precision.Pct(a / last.Close * 100m) : null,
            Volatility30D: Precision.Pct(TechnicalIndicators.RealizedVolatility(closes, 30)),
            Momentum7D: Precision.Pct(TechnicalIndicators.Momentum(closes, 7)),
            Momentum30D: Precision.Pct(TechnicalIndicators.Momentum(closes, 30)),
            Momentum90D: Precision.Pct(TechnicalIndicators.Momentum(closes, 90)),
            High20D: Precision.Significant(high20),
            High50D: Precision.Significant(high50),
            Breakout20D: high20 is { } h20 && last.Close > h20,
            Breakout50D: high50 is { } h50 && last.Close > h50,
            RelativeStrengthVsBenchmark30D: Precision.Pct(relativeStrength),
            AvgDollarVolume30D: Precision.Significant(AverageDollarVolume(candles, 30), 6));
    }

    /// <summary>
    /// Mean of close × volume over the trailing window, skipping zero-volume bars.
    /// Null when no bar in the window reports volume.
    /// </summary>
    public static decimal? AverageDollarVolume(IReadOnlyList<Candle> candles, int period)
    {
        var traded = candles.TakeLast(period).Where(c => c.Volume > 0).ToList();
        return traded.Count > 0 ? traded.Average(c => c.Volume * c.Close) : null;
    }
}
