using CryptoSignals.Core;

namespace CryptoSignals.Core.Tests;

/// <summary>Builders for synthetic candle series.</summary>
internal static class Series
{
    public static readonly DateOnly Start = new(2025, 1, 1);

    /// <summary>One candle per close, with high = low = close and the given volume.</summary>
    public static List<Candle> FromCloses(IEnumerable<decimal> closes, decimal volume = 1m, DateOnly? start = null) =>
        closes.Select((c, i) => new Candle((start ?? Start).AddDays(i), c, c, c, c, volume)).ToList();

    /// <summary>A series compounding by <paramref name="dailyChange"/> (0.01 = +1% a day).</summary>
    public static List<Candle> Compounding(int days, decimal dailyChange, decimal startPrice = 100m)
    {
        var closes = new List<decimal>(days);
        var price = startPrice;
        for (var i = 0; i < days; i++)
        {
            closes.Add(price);
            price *= 1m + dailyChange;
        }
        return FromCloses(closes);
    }

    public static decimal[] Constant(int count, decimal value) => Enumerable.Repeat(value, count).ToArray();
}
