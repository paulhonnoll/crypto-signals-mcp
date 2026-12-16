using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CryptoSignals.Core;
using Microsoft.Extensions.Options;

namespace CryptoSignals.Mcp.MarketData;

/// <summary>Thrown when the exchange does not list the requested product.</summary>
public sealed class UnknownSymbolException(string productId)
    : Exception($"Coinbase does not list '{productId}'.")
{
    public string ProductId { get; } = productId;
}

/// <summary>
/// Daily candles from Coinbase Exchange's public market-data API. No account or API key is needed.
/// See https://docs.cdp.coinbase.com/exchange/reference/exchangerestapi_getproductcandles
/// </summary>
public sealed class CoinbaseClient(HttpClient http, IOptions<CoinbaseOptions> options)
{
    private const int OneDaySeconds = 86_400; // granularity value for daily candles

    // A window of N days can straddle N+1 candles (both ends partial), so page one day under the limit.
    private readonly int _daysPerRequest = Math.Max(1, options.Value.MaxCandlesPerRequest - 1);

    /// <summary>
    /// The last <paramref name="days"/> daily candles for <paramref name="productId"/>, oldest first, including
    /// today's candle in progress. Returns fewer when the product has not been listed that long.
    /// </summary>
    public async Task<IReadOnlyList<Candle>> GetDailyCandlesAsync(string productId, int days, CancellationToken ct)
    {
        var end = DateTime.UtcNow.Date.AddDays(1);
        var start = end.AddDays(-days);
        var byDate = new SortedDictionary<DateOnly, Candle>();

        for (var windowEnd = end; windowEnd > start; windowEnd = windowEnd.AddDays(-_daysPerRequest))
        {
            var windowStart = windowEnd.AddDays(-_daysPerRequest) < start ? start : windowEnd.AddDays(-_daysPerRequest);
            var url = $"products/{Uri.EscapeDataString(productId)}/candles?granularity={OneDaySeconds}" +
                      $"&start={Iso(windowStart)}&end={Iso(windowEnd)}";

            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
                throw new UnknownSymbolException(productId);
            response.EnsureSuccessStatusCode();

            // Each row: [time, low, high, open, close, volume], newest first.
            var rows = await response.Content.ReadFromJsonAsync<decimal[][]>(ct) ?? [];
            if (rows.Length == 0) break; // before the product was listed

            foreach (var r in rows)
            {
                var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds((long)r[0]).UtcDateTime);
                byDate[date] = new Candle(date, Open: r[3], High: r[2], Low: r[1], Close: r[4], Volume: r[5]);
            }
        }

        if (byDate.Count == 0) throw new UnknownSymbolException(productId);
        return byDate.Values.TakeLast(days).ToList();
    }

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
