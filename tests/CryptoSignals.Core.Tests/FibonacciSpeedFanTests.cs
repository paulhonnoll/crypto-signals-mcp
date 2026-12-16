using CryptoSignals.Core.Fibonacci;

namespace CryptoSignals.Core.Tests;

public class FibonacciSpeedFanTests
{
    [Fact]
    public void Rays_are_projected_from_the_swing_low_through_the_swing()
    {
        // Swing low 100 on bar 0, swing high 200 on bar 4, evaluated on bar 8.
        // Ray r rises span·r/4 per bar, so on bar 8 it sits at 100 + 100·r·2.
        var candles = Bars(
            (105, 100, 104), (150, 120, 145), (170, 140, 165), (190, 160, 185),
            (200, 180, 195), (195, 175, 180), (192, 170, 185), (191, 172, 188), (193, 175, 190));

        var fan = FibonacciSpeedFan.Build(candles)!;

        Assert.Equal(100m, fan.SwingLow);
        Assert.Equal(200m, fan.SwingHigh);
        Assert.Equal(candles[4].Date, fan.SwingHighDate);
        Assert.Equal([176.4m, 200m, 223.6m], fan.Rays.Select(r => r.ValueNow));

        Assert.Equal(0.382m, fan.NearestSupport!.Ratio);    // close 190 sits above the 38.2% ray...
        Assert.Equal(0.5m, fan.NearestResistance!.Ratio);   // ...and below the 50% ray
    }

    [Fact]
    public void No_fan_when_the_low_is_the_latest_bar()
    {
        var falling = Bars((110, 100, 105), (100, 90, 95), (90, 80, 85), (80, 70, 75), (70, 60, 65), (60, 50, 55));
        Assert.Null(FibonacciSpeedFan.Build(falling));
    }

    [Fact]
    public void No_fan_when_the_swing_is_too_short()
    {
        var candles = Bars((105, 100, 104), (150, 120, 145), (140, 130, 135), (139, 131, 135), (138, 132, 135));
        Assert.Null(FibonacciSpeedFan.Build(candles, minSwingBars: 3));
    }

    private static List<Candle> Bars(params (int High, int Low, int Close)[] bars) =>
        bars.Select((b, i) => new Candle(Series.Start.AddDays(i), b.Close, b.High, b.Low, b.Close, 1m)).ToList();
}
