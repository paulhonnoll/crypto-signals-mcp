using CryptoSignals.Core.Indicators;

namespace CryptoSignals.Core.Tests;

public class TechnicalIndicatorsTests
{
    [Fact]
    public void Sma_averages_the_last_period_values()
    {
        Assert.Equal(4m, TechnicalIndicators.Sma([1m, 2m, 3m, 4m, 5m], 3));
    }

    [Fact]
    public void Indicators_return_null_when_history_is_too_short()
    {
        decimal[] closes = [1m, 2m, 3m];
        Assert.Null(TechnicalIndicators.Sma(closes, 4));
        Assert.Null(TechnicalIndicators.Ema(closes, 4));
        Assert.Null(TechnicalIndicators.Rsi(closes, 3));
        Assert.Null(TechnicalIndicators.Momentum(closes, 3));
        Assert.Null(TechnicalIndicators.RealizedVolatility(closes, 3));
        Assert.Null(TechnicalIndicators.HighestPrior(closes, 3));
    }

    [Fact]
    public void Ema_of_a_constant_series_is_the_constant()
    {
        Assert.Equal(42m, TechnicalIndicators.Ema(Series.Constant(50, 42m), 20));
    }

    [Fact]
    public void Ema_is_seeded_with_the_sma_then_smoothed()
    {
        // period 2: seed = (2+4)/2 = 3, k = 2/3 → 3 + (6-3)·2/3 = 5 → 5 + (8-5)·2/3 = 7
        var ema = TechnicalIndicators.Ema([2m, 4m, 6m, 8m], 2);
        Assert.Equal(7m, Math.Round(ema!.Value, 10));
    }

    [Fact]
    public void Rsi_uses_wilder_smoothing()
    {
        // period 2: first deltas +1, -1 → avg gain 0.5, avg loss 0.5
        // next delta +1 → gain (0.5·1 + 1)/2 = 0.75, loss (0.5·1 + 0)/2 = 0.25 → RS 3 → RSI 75
        Assert.Equal(75m, TechnicalIndicators.Rsi([10m, 11m, 10m, 11m], 2));
    }

    [Theory]
    [InlineData(new[] { 1.0, 2.0, 3.0, 4.0 }, 100.0)]
    [InlineData(new[] { 4.0, 3.0, 2.0, 1.0 }, 0.0)]
    [InlineData(new[] { 5.0, 5.0, 5.0, 5.0 }, 50.0)]
    public void Rsi_extremes(double[] closes, double expected)
    {
        Assert.Equal((decimal)expected, TechnicalIndicators.Rsi(closes.Select(c => (decimal)c).ToArray(), 3));
    }

    [Fact]
    public void True_range_includes_gaps_from_the_previous_close()
    {
        var candle = new Candle(Series.Start, 115m, High: 120m, Low: 110m, Close: 115m, Volume: 1m);
        Assert.Equal(20m, TechnicalIndicators.TrueRange(candle, previousClose: 100m));
    }

    [Fact]
    public void Atr_of_a_constant_range_is_that_range()
    {
        var candles = Enumerable.Range(0, 30)
            .Select(i => new Candle(Series.Start.AddDays(i), 100m, High: 101m, Low: 99m, Close: 100m, Volume: 1m))
            .ToList();
        Assert.Equal(2m, TechnicalIndicators.Atr(candles, 14));
    }

    [Fact]
    public void Momentum_is_percent_change_over_the_period()
    {
        Assert.Equal(10m, TechnicalIndicators.Momentum([100m, 105m, 110m], 2));
        Assert.Null(TechnicalIndicators.Momentum([0m, 105m, 110m], 2));
    }

    [Fact]
    public void Realized_volatility_of_a_flat_series_is_zero()
    {
        Assert.Equal(0m, TechnicalIndicators.RealizedVolatility(Series.Constant(40, 100m), 30));
    }

    [Fact]
    public void Realized_volatility_annualises_the_sample_standard_deviation()
    {
        // log returns ±ln(1.1), mean 0, sample variance = 4·ln(1.1)² / 3
        decimal[] closes = [100m, 110m, 100m, 110m, 100m];
        var a = Math.Log(1.1);
        var expected = Math.Sqrt(4 * a * a / 3 * 365) * 100;

        var actual = TechnicalIndicators.RealizedVolatility(closes, 4);
        Assert.Equal(expected, (double)actual!.Value, precision: 6);
    }

    [Fact]
    public void Highest_prior_excludes_the_latest_value()
    {
        Assert.Equal(5m, TechnicalIndicators.HighestPrior([1m, 5m, 3m, 10m], 3));
    }

    [Fact]
    public void Relative_strength_is_the_difference_in_returns()
    {
        var rs = TechnicalIndicators.RelativeStrength([100m, 120m], [100m, 105m], 1);
        Assert.Equal(15m, rs);
    }
}
