namespace CryptoSignals.Core.Indicators;

/// <summary>
/// Pure technical-indicator math over chronological series (oldest first). No I/O and no state.
/// Every method returns <c>null</c> when the series is too short to produce a meaningful value,
/// rather than a misleading zero.
/// </summary>
public static class TechnicalIndicators
{
    /// <summary>Calendar days per year. Crypto trades every day, so volatility annualises over 365, not 252.</summary>
    public const int TradingDaysPerYear = 365;

    /// <summary>Simple moving average of the last <paramref name="period"/> values.</summary>
    public static decimal? Sma(IReadOnlyList<decimal> values, int period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (values.Count < period) return null;

        var sum = 0m;
        for (var i = values.Count - period; i < values.Count; i++)
            sum += values[i];
        return sum / period;
    }

    /// <summary>
    /// Exponential moving average, seeded with the SMA of the first <paramref name="period"/> values
    /// (the conventional seed; seeding with the first value alone overweights one arbitrary bar).
    /// </summary>
    public static decimal? Ema(IReadOnlyList<decimal> values, int period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (values.Count < period) return null;

        var k = 2m / (period + 1);
        var ema = 0m;
        for (var i = 0; i < period; i++)
            ema += values[i];
        ema /= period;

        for (var i = period; i < values.Count; i++)
            ema += (values[i] - ema) * k;
        return ema;
    }

    /// <summary>Relative Strength Index using Wilder's smoothing. 100 = only gains, 0 = only losses, 50 = flat.</summary>
    public static decimal? Rsi(IReadOnlyList<decimal> closes, int period = 14)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (closes.Count < period + 1) return null;

        decimal avgGain = 0m, avgLoss = 0m;
        for (var i = 1; i <= period; i++)
        {
            var delta = closes[i] - closes[i - 1];
            if (delta > 0) avgGain += delta; else avgLoss -= delta;
        }
        avgGain /= period;
        avgLoss /= period;

        for (var i = period + 1; i < closes.Count; i++)
        {
            var delta = closes[i] - closes[i - 1];
            avgGain = (avgGain * (period - 1) + Math.Max(delta, 0m)) / period;
            avgLoss = (avgLoss * (period - 1) + Math.Max(-delta, 0m)) / period;
        }

        if (avgLoss == 0m) return avgGain == 0m ? 50m : 100m;
        var rs = avgGain / avgLoss;
        return 100m - 100m / (1m + rs);
    }

    /// <summary>Average True Range using Wilder's smoothing, in price units.</summary>
    public static decimal? Atr(IReadOnlyList<Candle> candles, int period = 14)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (candles.Count < period + 1) return null;

        var atr = 0m;
        for (var i = 1; i <= period; i++)
            atr += TrueRange(candles[i], candles[i - 1].Close);
        atr /= period;

        for (var i = period + 1; i < candles.Count; i++)
            atr = (atr * (period - 1) + TrueRange(candles[i], candles[i - 1].Close)) / period;
        return atr;
    }

    /// <summary>The largest of: today's range, and the gap from yesterday's close to today's high or low.</summary>
    public static decimal TrueRange(Candle candle, decimal previousClose) =>
        Math.Max(candle.High - candle.Low,
            Math.Max(Math.Abs(candle.High - previousClose), Math.Abs(candle.Low - previousClose)));

    /// <summary>Percentage change over the trailing <paramref name="period"/> bars.</summary>
    public static decimal? Momentum(IReadOnlyList<decimal> closes, int period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (closes.Count < period + 1) return null;

        var past = closes[^(period + 1)];
        if (past <= 0m) return null;
        return (closes[^1] - past) / past * 100m;
    }

    /// <summary>
    /// Annualised realised volatility, in percent, from the sample standard deviation of daily log returns
    /// over the trailing <paramref name="period"/> bars.
    /// </summary>
    public static decimal? RealizedVolatility(IReadOnlyList<decimal> closes, int period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 2);
        if (closes.Count < period + 1) return null;

        var returns = new List<double>(period);
        for (var i = closes.Count - period; i < closes.Count; i++)
        {
            if (closes[i - 1] <= 0m || closes[i] <= 0m) continue;
            var r = Math.Log((double)(closes[i] / closes[i - 1]));
            if (double.IsFinite(r)) returns.Add(r);
        }
        if (returns.Count < 2) return null;

        var mean = returns.Average();
        var variance = returns.Sum(r => (r - mean) * (r - mean)) / (returns.Count - 1);
        var annualised = Math.Sqrt(variance * TradingDaysPerYear) * 100d;
        return double.IsFinite(annualised) ? (decimal)annualised : null;
    }

    /// <summary>
    /// Highest value over the <paramref name="period"/> bars <em>before</em> the latest one, so a breakout
    /// test compares today against the prior range rather than a range that already contains today.
    /// </summary>
    public static decimal? HighestPrior(IReadOnlyList<decimal> values, int period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        if (values.Count < period + 1) return null;

        var max = decimal.MinValue;
        for (var i = values.Count - 1 - period; i < values.Count - 1; i++)
            if (values[i] > max) max = values[i];
        return max;
    }

    /// <summary>
    /// Out- or under-performance versus a benchmark, in percentage points of return over the period.
    /// +12 means the asset returned 12 points more than the benchmark. A difference (not a ratio) stays
    /// meaningful when the benchmark's own return is near zero or negative.
    /// </summary>
    public static decimal? RelativeStrength(IReadOnlyList<decimal> closes, IReadOnlyList<decimal> benchmarkCloses, int period)
    {
        var asset = Momentum(closes, period);
        var benchmark = Momentum(benchmarkCloses, period);
        return asset is { } a && benchmark is { } b ? a - b : null;
    }
}
