using System.ComponentModel.DataAnnotations;

namespace CryptoSignals.Core.Regime;

/// <summary>Tunable thresholds for <see cref="MarketRegimeScorer"/>.</summary>
public sealed record RegimeSettings
{
    /// <summary>30-day volatility this many times the 90-day volatility counts as an expansion.</summary>
    [Range(1.0, 10.0)] public decimal VolatilityExpansionThreshold { get; init; } = 1.20m;

    /// <summary>Days of prior transition scores that velocity is measured against.</summary>
    [Range(1, 60)] public int VelocityLookbackDays { get; init; } = 7;

    /// <summary>Days of prior Fear &amp; Greed readings that "sentiment improving" is measured against.</summary>
    [Range(1, 60)] public int FearGreedTrendDays { get; init; } = 7;

    /// <summary>Transition score needed (with the other conditions) to flag a bull transition.</summary>
    [Range(0.0, 100.0)] public decimal BullTransitionMinScore { get; init; } = 55m;

    /// <summary>Velocity, in score points, needed (with the other conditions) to flag a bull transition.</summary>
    [Range(0.0, 100.0)] public decimal BullTransitionMinVelocity { get; init; } = 10m;

    public static RegimeSettings Default { get; } = new();

    /// <summary>BTC history needed for every field, including SMA200 on each day of the velocity lookback.</summary>
    public int RequiredHistoryDays => 200 + VelocityLookbackDays + 1;

    /// <summary>Fear &amp; Greed history needed to judge the sentiment trend on each day of the velocity lookback.</summary>
    public int RequiredFearGreedDays => VelocityLookbackDays + FearGreedTrendDays + 1;
}
