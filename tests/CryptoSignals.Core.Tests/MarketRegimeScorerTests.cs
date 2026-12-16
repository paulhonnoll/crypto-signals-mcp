using System.ComponentModel.DataAnnotations;
using CryptoSignals.Core.Regime;

namespace CryptoSignals.Core.Tests;

public class MarketRegimeScorerTests
{
    [Fact]
    public void Health_score_is_neutral_at_the_midpoint_of_every_input()
    {
        // 22.5 (at SMA200) + 20 (flat momentum) + 7.5 (F&G 50)
        Assert.Equal(50m, MarketRegimeScorer.HealthScore(price: 100m, sma200: 100m, momentum30D: 0m, fearGreed: 50));
    }

    [Fact]
    public void Health_score_treats_missing_inputs_as_neutral()
    {
        Assert.Equal(50m, MarketRegimeScorer.HealthScore(price: 100m, sma200: null, momentum30D: null, fearGreed: null));
    }

    [Fact]
    public void Health_score_components_are_capped()
    {
        Assert.Equal(100m, MarketRegimeScorer.HealthScore(price: 200m, sma200: 100m, momentum30D: 90m, fearGreed: 100));
        Assert.Equal(0m, MarketRegimeScorer.HealthScore(price: 10m, sma200: 100m, momentum30D: -90m, fearGreed: 0));
    }

    [Fact]
    public void Every_condition_met_scores_one_hundred()
    {
        var all = new TransitionInputs(
            Price: 110m, Ema20: 105m, Ema50: 100m, Ema100: 95m, Sma200: 90m,
            Momentum7D: 2m, Momentum30D: 10m, Momentum90D: 20m,
            VolatilityExpansion: 1.5m, Breakout20: true, Breakout50: true,
            FearGreed: 70, FearGreedImproving: true);

        Assert.Equal(100m, MarketRegimeScorer.TransitionScore(all));
        Assert.Equal(100m, MarketRegimeScorer.TransitionQualityScore(all));
    }

    [Fact]
    public void No_condition_met_scores_zero()
    {
        var none = new TransitionInputs(
            Price: 80m, Ema20: 85m, Ema50: 90m, Ema100: 95m, Sma200: 100m,
            Momentum7D: -2m, Momentum30D: -10m, Momentum90D: -20m,
            VolatilityExpansion: 0.8m, Breakout20: false, Breakout50: false,
            FearGreed: 20, FearGreedImproving: false);

        Assert.Equal(0m, MarketRegimeScorer.TransitionScore(none));
        Assert.Equal(0m, MarketRegimeScorer.TransitionQualityScore(none));
    }

    [Fact]
    public void Volatility_threshold_comes_from_settings()
    {
        var inputs = new TransitionInputs(
            Price: 100m, Ema20: null, Ema50: null, Ema100: null, Sma200: null,
            Momentum7D: null, Momentum30D: null, Momentum90D: null,
            VolatilityExpansion: 1.3m, Breakout20: false, Breakout50: false,
            FearGreed: null, FearGreedImproving: false);

        Assert.Equal(20m, MarketRegimeScorer.TransitionScore(inputs));
        Assert.Equal(0m, MarketRegimeScorer.TransitionScore(inputs, new RegimeSettings { VolatilityExpansionThreshold = 1.5m }));
    }

    [Theory]
    [InlineData(10, HealthLabel.Bear)]
    [InlineData(30, HealthLabel.Accumulation)]
    [InlineData(55, HealthLabel.Bull)]
    [InlineData(80, HealthLabel.Mania)]
    public void Health_bands(int score, HealthLabel expected) =>
        Assert.Equal(expected, MarketRegimeScorer.ToHealthLabel(score));

    [Theory]
    [InlineData(29.9, TransitionState.Bear)]
    [InlineData(30, TransitionState.Accumulation)]
    [InlineData(50, TransitionState.Transition)]
    [InlineData(70, TransitionState.Bull)]
    [InlineData(90, TransitionState.Mania)]
    public void Transition_bands(double score, TransitionState expected) =>
        Assert.Equal(expected, MarketRegimeScorer.ToTransitionState((decimal)score));

    [Fact]
    public void A_steady_uptrend_reads_as_a_strong_market()
    {
        var report = MarketRegimeScorer.Evaluate(Series.Compounding(220, 0.01m), []);

        Assert.Equal(HealthLabel.Mania, report.Health);
        Assert.True(report.TransitionScore >= 80m, $"transition score {report.TransitionScore}");
        Assert.True(report.Breakout20D);
        Assert.True(report.Breakout50D);
        Assert.NotNull(report.Sma200);
    }

    [Fact]
    public void A_steady_downtrend_reads_as_a_bear_market()
    {
        var report = MarketRegimeScorer.Evaluate(Series.Compounding(220, -0.01m), []);

        Assert.Equal(HealthLabel.Bear, report.Health);
        Assert.Equal(TransitionState.Bear, report.Transition);
        Assert.False(report.IsBullTransition);
    }

    [Fact]
    public void Velocity_needs_prior_days()
    {
        Assert.Null(MarketRegimeScorer.Evaluate(Series.FromCloses([100m]), []).TransitionVelocity);
        Assert.NotNull(MarketRegimeScorer.Evaluate(Series.FromCloses([100m, 101m]), []).TransitionVelocity);
    }

    [Fact]
    public void Rising_fear_and_greed_counts_as_improving()
    {
        var candles = Series.Compounding(30, 0.01m);
        var readings = Enumerable.Range(0, 10)
            .Select(i => new FearGreedReading(candles[^1].Date.AddDays(i - 9), 20 + i * 5, "test"))
            .ToList();

        var report = MarketRegimeScorer.Evaluate(candles, readings);

        Assert.True(report.FearGreedImproving);
        Assert.Equal(65, report.FearGreed!.Value);
    }

    [Fact]
    public void Latest_fear_and_greed_reading_is_used_when_today_is_not_published_yet()
    {
        var candles = Series.Compounding(30, 0.01m);
        var report = MarketRegimeScorer.Evaluate(candles, [new FearGreedReading(candles[^1].Date.AddDays(-1), 40, "Fear")]);

        Assert.Equal(40, report.FearGreed!.Value);
    }

    [Fact]
    public void Invalid_settings_are_rejected()
    {
        var bad = new RegimeSettings { VelocityLookbackDays = 0 };
        Assert.Throws<ValidationException>(() => MarketRegimeScorer.Evaluate(Series.FromCloses([100m]), [], bad));
    }
}
