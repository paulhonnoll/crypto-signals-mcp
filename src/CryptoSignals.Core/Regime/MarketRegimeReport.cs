namespace CryptoSignals.Core.Regime;

/// <summary>Slow macro read of the crypto market: how healthy is the trend?</summary>
public enum HealthLabel { Bear, Accumulation, Bull, Mania }

/// <summary>Fast read: where is the market in a bear-to-bull turn?</summary>
public enum TransitionState { Bear, Accumulation, Transition, Bull, Mania }

/// <summary>One daily reading of the Crypto Fear &amp; Greed Index (0 = extreme fear, 100 = extreme greed).</summary>
public sealed record FearGreedReading(DateOnly Date, int Value, string Label);

/// <summary>The inputs the transition and quality scores are built from, all measured on BTC daily closes.</summary>
public sealed record TransitionInputs(
    decimal Price,
    decimal? Ema20,
    decimal? Ema50,
    decimal? Ema100,
    decimal? Sma200,
    decimal? Momentum7D,
    decimal? Momentum30D,
    decimal? Momentum90D,
    decimal? VolatilityExpansion,
    bool Breakout20,
    bool Breakout50,
    int? FearGreed,
    bool FearGreedImproving);

/// <summary>Market regime as of <see cref="Date"/>, derived from BTC as the market's bellwether.</summary>
public sealed record MarketRegimeReport(
    DateOnly Date,
    decimal BtcPrice,
    decimal HealthScore,
    HealthLabel Health,
    decimal TransitionScore,
    TransitionState Transition,
    decimal TransitionQualityScore,
    decimal? TransitionVelocity,
    bool IsBullTransition,
    FearGreedReading? FearGreed,
    bool FearGreedImproving,
    decimal? Sma200,
    decimal? Ema20,
    decimal? Ema50,
    decimal? Ema100,
    decimal? Ema200,
    decimal? Momentum7D,
    decimal? Momentum30D,
    decimal? Momentum90D,
    decimal? Volatility30D,
    decimal? Volatility90D,
    decimal? VolatilityExpansionRatio,
    bool Breakout20D,
    bool Breakout50D);
