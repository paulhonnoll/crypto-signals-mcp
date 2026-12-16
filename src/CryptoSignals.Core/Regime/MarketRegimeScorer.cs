using CryptoSignals.Core.Indicators;

namespace CryptoSignals.Core.Regime;

/// <summary>
/// Scores the crypto market regime from BTC daily candles and the Fear &amp; Greed Index.
/// <list type="bullet">
/// <item><b>Health score</b> (slow): where price sits against its 200-day average, 30-day momentum, sentiment.</item>
/// <item><b>Transition score</b> (fast): a checklist of trend, momentum, volatility, breakout and sentiment
/// conditions that tend to line up when a market turns from bear to bull.</item>
/// <item><b>Velocity</b>: how fast the transition score is rising against its own recent days.</item>
/// </list>
/// Stateless: velocity is computed by re-scoring the prior days from the same candles, so no stored history is needed.
/// </summary>
public static class MarketRegimeScorer
{
    /// <param name="btc">BTC daily candles, oldest first. The latest candle is the day being scored.</param>
    /// <param name="fearGreed">Fear &amp; Greed readings in any order; may be empty if the index is unavailable.</param>
    /// <param name="settings">Thresholds; <see cref="RegimeSettings.Default"/> when omitted.</param>
    public static MarketRegimeReport Evaluate(
        IReadOnlyList<Candle> btc, IReadOnlyList<FearGreedReading> fearGreed, RegimeSettings? settings = null)
    {
        var s = Settings.EnsureValid(settings ?? RegimeSettings.Default);
        if (btc.Count == 0)
            throw new ArgumentException("At least one BTC candle is required.", nameof(btc));

        var fg = fearGreed.OrderBy(r => r.Date).ToList();
        var closes = btc.Select(c => c.Close).ToArray();
        var end = closes.Length - 1;

        var today = Measure(closes, end, btc[end].Date, fg, s);

        var priorScores = Enumerable.Range(1, s.VelocityLookbackDays)
            .Select(offset => end - offset)
            .Where(i => i >= 0)
            .Select(i => TransitionScore(Measure(closes, i, btc[i].Date, fg, s).Inputs, s))
            .ToList();

        var transition = TransitionScore(today.Inputs, s);
        decimal? velocity = priorScores.Count > 0 ? Math.Round(transition - priorScores.Average(), 1) : null;
        var health = HealthScore(today.Inputs.Price, today.Inputs.Sma200, today.Inputs.Momentum30D, today.Inputs.FearGreed);

        var isBullTransition =
            transition >= s.BullTransitionMinScore &&
            velocity > s.BullTransitionMinVelocity &&
            IsExpanding(today.Inputs, s) &&
            (today.Inputs.Breakout20 || today.Inputs.Breakout50);

        var x = today.Inputs;
        return new MarketRegimeReport(
            Date: btc[end].Date,
            BtcPrice: x.Price,
            HealthScore: health,
            Health: ToHealthLabel(health),
            TransitionScore: transition,
            Transition: ToTransitionState(transition),
            TransitionQualityScore: TransitionQualityScore(x, s),
            TransitionVelocity: velocity,
            IsBullTransition: isBullTransition,
            FearGreed: today.Reading,
            FearGreedImproving: x.FearGreedImproving,
            Sma200: Precision.Significant(x.Sma200),
            Ema20: Precision.Significant(x.Ema20),
            Ema50: Precision.Significant(x.Ema50),
            Ema100: Precision.Significant(x.Ema100),
            Ema200: Precision.Significant(today.Ema200),
            Momentum7D: Precision.Pct(x.Momentum7D),
            Momentum30D: Precision.Pct(x.Momentum30D),
            Momentum90D: Precision.Pct(x.Momentum90D),
            Volatility30D: Precision.Pct(today.Volatility30D),
            Volatility90D: Precision.Pct(today.Volatility90D),
            VolatilityExpansionRatio: Precision.Pct(x.VolatilityExpansion),
            Breakout20D: x.Breakout20,
            Breakout50D: x.Breakout50);
    }

    /// <summary>
    /// Macro health, 0-100. BTC vs its 200-day SMA is worth 45 points (-20% → 0, +20% → 45), 30-day momentum
    /// 40 points (-30% → 0, +30% → 40), and Fear &amp; Greed 15 points. A missing input scores its midpoint.
    /// </summary>
    public static decimal HealthScore(decimal price, decimal? sma200, decimal? momentum30D, int? fearGreed)
    {
        var score = 0m;

        if (sma200 is > 0m)
        {
            var pctAbove = (price - sma200.Value) / sma200.Value * 100m;
            score += Math.Clamp((pctAbove + 20m) / 40m * 45m, 0m, 45m);
        }
        else score += 22.5m;

        score += momentum30D is { } m
            ? Math.Clamp((m + 30m) / 60m * 40m, 0m, 40m)
            : 20m;

        score += fearGreed is { } fg ? fg / 100m * 15m : 7.5m;

        return Math.Round(Math.Clamp(score, 0m, 100m), 1);
    }

    /// <summary>
    /// Bear-to-bull checklist, 0-100: trend 30 (price above EMA50, EMA100, SMA200), momentum 20, volatility
    /// expansion 20, breakouts 20, moving-average alignment 10, sentiment recovery 10.
    /// </summary>
    public static decimal TransitionScore(TransitionInputs x, RegimeSettings? settings = null)
    {
        var s = settings ?? RegimeSettings.Default;
        var score = 0m;

        if (x.Ema50 is > 0m && x.Price > x.Ema50) score += 10m;
        if (x.Ema100 is > 0m && x.Price > x.Ema100) score += 10m;
        if (x.Sma200 is > 0m && x.Price > x.Sma200) score += 10m;

        if (x.Momentum30D is > 5m) score += 10m;
        if (x.Momentum7D is > 0m) score += 5m;
        if (x.Momentum90D is > 0m) score += 5m;

        if (IsExpanding(x, s)) score += 20m;

        if (x.Breakout20) score += 10m;
        if (x.Breakout50) score += 10m;

        if (IsAligned(x)) score += 10m;

        if (x.FearGreed is > 50) score += 5m;
        if (x.FearGreedImproving) score += 5m;

        return Math.Round(Math.Clamp(score, 0m, 100m), 1);
    }

    /// <summary>
    /// Separates structural turns from fakeouts, 0-100. Ignores where price sits against the averages (a fakeout can
    /// get above them) and weighs the things that are hard to fake: volatility expansion, breakouts, the averages
    /// themselves lining up, accelerating momentum, and improving sentiment.
    /// </summary>
    public static decimal TransitionQualityScore(TransitionInputs x, RegimeSettings? settings = null)
    {
        var s = settings ?? RegimeSettings.Default;
        const decimal maxRaw = 85m;
        var raw = 0m;

        if (IsExpanding(x, s)) raw += 20m;
        if (x.Breakout20) raw += 10m;
        if (x.Breakout50) raw += 10m;
        if (x.Ema20 is > 0m && x.Ema50 is > 0m && x.Ema20 > x.Ema50) raw += 10m;
        if (x.Ema50 is > 0m && x.Ema100 is > 0m && x.Ema50 > x.Ema100) raw += 10m;
        if (x.Momentum7D is > 0m) raw += 5m;
        if (x.Momentum30D is > 5m) raw += 10m;
        if (x.FearGreedImproving) raw += 10m;

        return Math.Round(raw / maxRaw * 100m, 1);
    }

    public static HealthLabel ToHealthLabel(decimal score) => score switch
    {
        >= 80m => HealthLabel.Mania,
        >= 55m => HealthLabel.Bull,
        >= 30m => HealthLabel.Accumulation,
        _ => HealthLabel.Bear,
    };

    public static TransitionState ToTransitionState(decimal score) => score switch
    {
        >= 90m => TransitionState.Mania,
        >= 70m => TransitionState.Bull,
        >= 50m => TransitionState.Transition,
        >= 30m => TransitionState.Accumulation,
        _ => TransitionState.Bear,
    };

    private static bool IsExpanding(TransitionInputs x, RegimeSettings s) =>
        x.VolatilityExpansion > s.VolatilityExpansionThreshold;

    private static bool IsAligned(TransitionInputs x) =>
        x.Ema20 is > 0m && x.Ema50 is > 0m && x.Ema100 is > 0m &&
        x.Ema20 > x.Ema50 && x.Ema50 > x.Ema100;

    private sealed record DayMeasure(
        TransitionInputs Inputs, FearGreedReading? Reading, decimal? Ema200, decimal? Volatility30D, decimal? Volatility90D);

    /// <summary>Measure every input as of <paramref name="endIndex"/>, using only data available on that day.</summary>
    private static DayMeasure Measure(
        decimal[] allCloses, int endIndex, DateOnly date, IReadOnlyList<FearGreedReading> fearGreed, RegimeSettings s)
    {
        var closes = new ArraySegment<decimal>(allCloses, 0, endIndex + 1);
        var price = closes[^1];

        var vol30 = TechnicalIndicators.RealizedVolatility(closes, 30);
        var vol90 = TechnicalIndicators.RealizedVolatility(closes, 90);
        decimal? expansion = vol30 is { } v30 && vol90 is > 0m ? v30 / vol90.Value : null;

        var high20 = TechnicalIndicators.HighestPrior(closes, 20);
        var high50 = TechnicalIndicators.HighestPrior(closes, 50);

        // Latest reading on or before the day: the index publishes once a day, so today's may not be out yet.
        var reading = fearGreed.LastOrDefault(r => r.Date <= date);
        var improving = false;
        if (reading is not null)
        {
            var prior = fearGreed.Where(r => r.Date < reading.Date).TakeLast(s.FearGreedTrendDays).ToList();
            improving = prior.Count > 0 && reading.Value > prior.Average(r => r.Value);
        }

        var inputs = new TransitionInputs(
            Price: price,
            Ema20: TechnicalIndicators.Ema(closes, 20),
            Ema50: TechnicalIndicators.Ema(closes, 50),
            Ema100: TechnicalIndicators.Ema(closes, 100),
            Sma200: TechnicalIndicators.Sma(closes, 200),
            Momentum7D: TechnicalIndicators.Momentum(closes, 7),
            Momentum30D: TechnicalIndicators.Momentum(closes, 30),
            Momentum90D: TechnicalIndicators.Momentum(closes, 90),
            VolatilityExpansion: expansion,
            Breakout20: high20 is { } h20 && price > h20,
            Breakout50: high50 is { } h50 && price > h50,
            FearGreed: reading?.Value,
            FearGreedImproving: improving);

        return new DayMeasure(inputs, reading, TechnicalIndicators.Ema(closes, 200), vol30, vol90);
    }
}
