using System.ComponentModel.DataAnnotations;

namespace CryptoSignals.Mcp;

/// <summary>
/// Everything the server lets you tune, bound from the <c>CryptoSignals</c> section of appsettings.json.
/// Any value can be overridden with an environment variable, e.g. <c>CryptoSignals__MarketData__CacheMinutes=1</c>.
/// </summary>
public sealed class ServerOptions
{
    public const string SectionName = "CryptoSignals";

    /// <summary>Sent with every request; public APIs (Coinbase in particular) reject anonymous clients.</summary>
    [Required] public string UserAgent { get; set; } = "";
}

/// <summary>Connection settings shared by every HTTP data source.</summary>
public abstract class HttpSourceOptions
{
    [Required, Url] public string BaseUrl { get; set; } = "";
    [Range(1, 300)] public int TimeoutSeconds { get; set; }

    /// <summary>How long a pooled connection lives before it is recycled, so DNS changes are picked up.</summary>
    [Range(1, 1440)] public int ConnectionLifetimeMinutes { get; set; }
}

public sealed class CoinbaseOptions : HttpSourceOptions
{
    public const string SectionName = $"{ServerOptions.SectionName}:Coinbase";

    /// <summary>Most daily candles the API returns per request; longer histories are fetched in pages of this size.</summary>
    [Range(1, 10_000)] public int MaxCandlesPerRequest { get; set; }
}

public sealed class FearGreedOptions : HttpSourceOptions
{
    public const string SectionName = $"{ServerOptions.SectionName}:FearGreed";
}

public sealed class MarketDataOptions
{
    public const string SectionName = $"{ServerOptions.SectionName}:MarketData";

    /// <summary>
    /// Daily candles fetched and cached per symbol. Tools slice this window, so it must cover the longest lookback
    /// any of them needs (the regime's SMA200 on each day of its velocity window).
    /// </summary>
    [Range(30, 2000)] public int HistoryDays { get; set; }

    [Range(0, 1440)] public int CacheMinutes { get; set; }

    [Range(1, 32)] public int MaxConcurrentRequests { get; set; }

    /// <summary>Market bellwether: drives the regime and is the yardstick for relative strength.</summary>
    [Required] public string BenchmarkSymbol { get; set; } = "";
}

public sealed class ToolOptions
{
    public const string SectionName = $"{ServerOptions.SectionName}:Tools";

    [Range(2, 200)] public int MaxRankedAssets { get; set; }
    [Range(1, 2000)] public int DefaultFanLookbackDays { get; set; }
    [Range(1, 2000)] public int MinFanLookbackDays { get; set; }
    [Range(1, 2000)] public int DefaultPriceHistoryDays { get; set; }
}
