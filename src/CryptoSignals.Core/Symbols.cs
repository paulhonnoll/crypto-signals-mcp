namespace CryptoSignals.Core;

/// <summary>Turns the ways people write a crypto pair into an exchange product id such as <c>BTC-USD</c>.</summary>
public static class Symbols
{
    // Only USD-family quotes are split off a run-together symbol: "STETH" is a ticker, not ST quoted in ETH.
    // Other quotes need a separator ("ETH-BTC").
    private static readonly string[] QuoteCurrencies = ["USDC", "USDT", "USD"];

    /// <summary>
    /// "btc" → "BTC-USD", "BTCUSD" → "BTC-USD", "eth/usdt" → "ETH-USDT", "ETH-BTC" → "ETH-BTC".
    /// A bare ticker is quoted in USD.
    /// </summary>
    public static string ToProductId(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var s = symbol.Trim().ToUpperInvariant().Replace('/', '-').Replace('_', '-');

        if (s.Contains('-'))
        {
            var parts = s.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new ArgumentException($"'{symbol}' is not a valid pair.", nameof(symbol));
            return $"{parts[0]}-{parts[1]}";
        }

        foreach (var quote in QuoteCurrencies)
            if (s.Length > quote.Length + 1 && s.EndsWith(quote, StringComparison.Ordinal))
                return $"{s[..^quote.Length]}-{quote}";

        return $"{s}-USD";
    }
}
