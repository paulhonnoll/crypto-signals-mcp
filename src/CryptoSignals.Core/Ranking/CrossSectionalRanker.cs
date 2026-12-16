using CryptoSignals.Core.Indicators;

namespace CryptoSignals.Core.Ranking;

/// <summary>One asset's place in a cross-sectional ranking. Component scores are percentiles (0-100) within the set.</summary>
public sealed record RankedAsset(
    int Rank,
    string Symbol,
    decimal CompositeScore,
    decimal? MomentumScore,
    decimal? RelativeStrengthScore,
    decimal? LiquidityScore,
    IndicatorSnapshot Indicators);

/// <summary>
/// Ranks a set of assets against each other. Each factor is converted to a percentile within the set, so the
/// scores answer "how does this asset compare with the others I asked about", not "is this good in absolute terms".
/// </summary>
public static class CrossSectionalRanker
{
    /// <summary>Percentile given when only one asset has a value for a factor.</summary>
    public const decimal SingleValuePercentile = 50m;

    /// <param name="regimeScore">Market health score (0-100) shared by every asset; it shifts all composites equally
    /// so a strong ranking in a bear market still reads lower than the same ranking in a bull market.</param>
    /// <param name="weights">Factor weights; <see cref="RankingWeights.Default"/> when omitted.</param>
    public static IReadOnlyList<RankedAsset> Rank(
        IReadOnlyList<IndicatorSnapshot> assets, decimal? regimeScore = null, RankingWeights? weights = null)
    {
        var w = Settings.EnsureValid(weights ?? RankingWeights.Default);
        var momentum = PercentileRanks(assets.Select(a => a.Momentum30D).ToList());
        var relative = PercentileRanks(assets.Select(a => a.RelativeStrengthVsBenchmark30D).ToList());
        var liquidity = PercentileRanks(assets.Select(a => a.AvgDollarVolume30D).ToList());
        var regime = regimeScore ?? w.NeutralScore;

        return assets
            .Select((asset, i) => (
                asset,
                momentum: momentum[i],
                relative: relative[i],
                liquidity: liquidity[i],
                composite: Math.Round(
                    (momentum[i] ?? w.NeutralScore) * w.Momentum +
                    (relative[i] ?? w.NeutralScore) * w.RelativeStrength +
                    regime * w.Regime +
                    (liquidity[i] ?? w.NeutralScore) * w.Liquidity, 2)))
            .OrderByDescending(x => x.composite)
            .ThenBy(x => x.asset.Symbol, StringComparer.Ordinal)
            .Select((x, i) => new RankedAsset(i + 1, x.asset.Symbol, x.composite, x.momentum, x.relative, x.liquidity, x.asset))
            .ToList();
    }

    /// <summary>
    /// Percentile rank (0 = lowest, 100 = highest) of each value among the non-null values. Ties share their
    /// average rank, a single value scores 50, and nulls stay null.
    /// </summary>
    public static IReadOnlyList<decimal?> PercentileRanks(IReadOnlyList<decimal?> values)
    {
        var result = new decimal?[values.Count];
        var present = values
            .Select((v, i) => (Value: v, Index: i))
            .Where(x => x.Value.HasValue)
            .OrderBy(x => x.Value!.Value)
            .ToList();

        if (present.Count == 1)
        {
            result[present[0].Index] = SingleValuePercentile;
            return result;
        }

        var pos = 0;
        while (pos < present.Count)
        {
            var end = pos;
            while (end + 1 < present.Count && present[end + 1].Value == present[pos].Value) end++;

            var averagePosition = (pos + end) / 2m;
            var percentile = Math.Round(averagePosition / (present.Count - 1) * 100m, 2);
            for (var k = pos; k <= end; k++) result[present[k].Index] = percentile;
            pos = end + 1;
        }
        return result;
    }
}
