using System.ComponentModel.DataAnnotations;

namespace CryptoSignals.Core.Ranking;

/// <summary>How much each factor contributes to the composite score. The four weights must sum to 1.</summary>
public sealed record RankingWeights : IValidatableObject
{
    [Range(0.0, 1.0)] public decimal Momentum { get; init; } = 0.40m;
    [Range(0.0, 1.0)] public decimal RelativeStrength { get; init; } = 0.30m;
    [Range(0.0, 1.0)] public decimal Regime { get; init; } = 0.20m;
    [Range(0.0, 1.0)] public decimal Liquidity { get; init; } = 0.10m;

    /// <summary>Score used for a factor an asset has no data for, so a gap is neutral rather than a penalty.</summary>
    [Range(0.0, 100.0)] public decimal NeutralScore { get; init; } = 50m;

    public static RankingWeights Default { get; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var sum = Momentum + RelativeStrength + Regime + Liquidity;
        if (Math.Abs(sum - 1m) > 0.0001m)
            yield return new ValidationResult($"Ranking weights must sum to 1 (they sum to {sum}).",
                [nameof(Momentum), nameof(RelativeStrength), nameof(Regime), nameof(Liquidity)]);
    }
}
