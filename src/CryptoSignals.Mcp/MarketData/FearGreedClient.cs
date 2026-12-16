using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CryptoSignals.Core.Regime;

namespace CryptoSignals.Mcp.MarketData;

/// <summary>
/// The Crypto Fear &amp; Greed Index from alternative.me (free, no key). See https://alternative.me/crypto/fear-and-greed-index/
/// </summary>
public sealed class FearGreedClient(HttpClient http)
{
    /// <summary>The last <paramref name="days"/> daily readings, oldest first.</summary>
    public async Task<IReadOnlyList<FearGreedReading>> GetHistoryAsync(int days, CancellationToken ct)
    {
        var response = await http.GetFromJsonAsync<Response>($"fng/?limit={days}", ct);
        return (response?.Data ?? [])
            .Select(row => new FearGreedReading(
                DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(long.Parse(row.Timestamp, CultureInfo.InvariantCulture)).UtcDateTime),
                int.Parse(row.Value, CultureInfo.InvariantCulture),
                row.Classification))
            .OrderBy(r => r.Date)
            .ToList();
    }

    private sealed record Response([property: JsonPropertyName("data")] List<Row>? Data);

    private sealed record Row(
        [property: JsonPropertyName("value")] string Value,
        [property: JsonPropertyName("value_classification")] string Classification,
        [property: JsonPropertyName("timestamp")] string Timestamp);
}
