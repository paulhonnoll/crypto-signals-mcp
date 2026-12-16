using System.ComponentModel.DataAnnotations;
using CryptoSignals.Core.Indicators;
using CryptoSignals.Core.Ranking;

namespace CryptoSignals.Core.Tests;

public class CrossSectionalRankerTests
{
    [Fact]
    public void Percentiles_span_zero_to_one_hundred()
    {
        Assert.Equal([0m, 50m, 100m], CrossSectionalRanker.PercentileRanks([10m, 20m, 30m]));
    }

    [Fact]
    public void Ties_share_their_average_rank()
    {
        Assert.Equal([25m, 25m, 100m], CrossSectionalRanker.PercentileRanks([10m, 10m, 30m]));
    }

    [Fact]
    public void Nulls_stay_null_and_a_lone_value_is_neutral()
    {
        Assert.Equal([null, 50m, null], CrossSectionalRanker.PercentileRanks([null, 7m, null]));
    }

    [Fact]
    public void Composite_combines_factor_percentiles_with_the_regime()
    {
        var strong = Snapshot("STRONG-USD", momentum: 30m, relative: 10m, dollarVolume: 1_000_000m);
        var weak = Snapshot("WEAK-USD", momentum: -10m, relative: -5m, dollarVolume: 1_000m);

        var ranked = CrossSectionalRanker.Rank([weak, strong], regimeScore: 50m);

        // strong: 100·0.4 + 100·0.3 + 50·0.2 + 100·0.1 = 90; weak: 0 + 0 + 10 + 0 = 10
        Assert.Equal(["STRONG-USD", "WEAK-USD"], ranked.Select(r => r.Symbol));
        Assert.Equal([1, 2], ranked.Select(r => r.Rank));
        Assert.Equal(90m, ranked[0].CompositeScore);
        Assert.Equal(10m, ranked[1].CompositeScore);
    }

    [Fact]
    public void Custom_weights_change_the_ranking()
    {
        var momentum = Snapshot("MOMO-USD", momentum: 30m, relative: -5m, dollarVolume: 1_000m);
        var liquid = Snapshot("LIQUID-USD", momentum: -10m, relative: 10m, dollarVolume: 1_000_000m);
        var liquidityOnly = new RankingWeights { Momentum = 0m, RelativeStrength = 0m, Regime = 0m, Liquidity = 1m };

        var ranked = CrossSectionalRanker.Rank([momentum, liquid], weights: liquidityOnly);

        Assert.Equal("LIQUID-USD", ranked[0].Symbol);
        Assert.Equal(100m, ranked[0].CompositeScore);
    }

    [Fact]
    public void Weights_that_do_not_sum_to_one_are_rejected()
    {
        var bad = new RankingWeights { Momentum = 0.9m };
        Assert.Throws<ValidationException>(() => CrossSectionalRanker.Rank([], weights: bad));
    }

    private static IndicatorSnapshot Snapshot(string symbol, decimal momentum, decimal relative, decimal dollarVolume) =>
        IndicatorCalculator.Calculate(symbol, Series.FromCloses([100m])) with
        {
            Momentum30D = momentum,
            RelativeStrengthVsBenchmark30D = relative,
            AvgDollarVolume30D = dollarVolume,
        };
}
