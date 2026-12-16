using CryptoSignals.Core.Indicators;

namespace CryptoSignals.Core.Tests;

public class IndicatorCalculatorTests
{
    [Fact]
    public void Close_above_the_prior_20_day_high_is_a_breakout()
    {
        var candles = Series.FromCloses([.. Series.Constant(30, 100m), 120m]);

        var snapshot = IndicatorCalculator.Calculate("TEST-USD", candles);

        Assert.Equal(100m, snapshot.High20D);
        Assert.True(snapshot.Breakout20D);
        Assert.False(snapshot.Breakout50D); // not enough history for a 50-day range
        Assert.Null(snapshot.High50D);
    }

    [Fact]
    public void Long_lookbacks_are_null_when_history_is_short()
    {
        var snapshot = IndicatorCalculator.Calculate("TEST-USD", Series.Compounding(60, 0.01m));

        Assert.NotNull(snapshot.Sma50);
        Assert.Null(snapshot.Sma200);
        Assert.Null(snapshot.Momentum90D);
        Assert.Equal(60, snapshot.CandleCount);
    }

    [Fact]
    public void Relative_strength_ignores_benchmark_candles_after_the_asset_last_date()
    {
        var asset = Series.FromCloses([.. Series.Constant(30, 100m), 110m]);  // +10% over 30 days
        var benchmark = Series.FromCloses([.. Series.Constant(31, 100m), 500m]); // flat, then a jump the asset never saw

        var snapshot = IndicatorCalculator.Calculate("TEST-USD", asset, benchmark);

        Assert.Equal(10m, snapshot.RelativeStrengthVsBenchmark30D);
    }

    [Fact]
    public void Average_dollar_volume_skips_bars_without_volume()
    {
        var candles = Series.FromCloses([10m, 10m, 10m], volume: 5m);
        candles[1] = candles[1] with { Volume = 0m };

        Assert.Equal(50m, IndicatorCalculator.AverageDollarVolume(candles, 30));
        Assert.Null(IndicatorCalculator.AverageDollarVolume(Series.FromCloses([10m], volume: 0m), 30));
    }

    [Fact]
    public void Empty_history_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => IndicatorCalculator.Calculate("TEST-USD", []));
    }
}
