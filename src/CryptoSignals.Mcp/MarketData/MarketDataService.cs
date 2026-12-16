using CryptoSignals.Core;
using CryptoSignals.Core.Indicators;
using CryptoSignals.Core.Regime;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CryptoSignals.Mcp.MarketData;

/// <summary>
/// Fetches market data with a short cache, so a conversation that asks about BTC five times makes one request,
/// and with a cap on concurrent requests to stay well inside the public APIs' rate limits.
/// </summary>
public sealed class MarketDataService
{
    private readonly CoinbaseClient _coinbase;
    private readonly FearGreedClient _fearGreed;
    private readonly IMemoryCache _cache;
    private readonly ILogger<MarketDataService> _logger;
    private readonly MarketDataOptions _options;
    private readonly RegimeSettings _regime;
    private readonly SemaphoreSlim _throttle;

    public MarketDataService(
        CoinbaseClient coinbase,
        FearGreedClient fearGreed,
        IMemoryCache cache,
        IOptions<MarketDataOptions> options,
        IOptions<RegimeSettings> regime,
        ILogger<MarketDataService> logger)
    {
        _coinbase = coinbase;
        _fearGreed = fearGreed;
        _cache = cache;
        _logger = logger;
        _options = options.Value;
        _regime = regime.Value;
        _throttle = new SemaphoreSlim(_options.MaxConcurrentRequests);
        BenchmarkProductId = Symbols.ToProductId(_options.BenchmarkSymbol);

        var needed = Math.Max(_regime.RequiredHistoryDays, IndicatorCalculator.RecommendedHistoryDays);
        if (_options.HistoryDays < needed)
            throw new OptionsValidationException(MarketDataOptions.SectionName, typeof(MarketDataOptions),
                [$"HistoryDays is {_options.HistoryDays} but the indicators and regime settings need at least {needed}."]);
    }

    /// <summary>The benchmark as an exchange product id, e.g. BTC-USD.</summary>
    public string BenchmarkProductId { get; }

    /// <summary>Longest history any request can ask for.</summary>
    public int MaxHistoryDays => _options.HistoryDays;

    /// <summary>The last <paramref name="days"/> daily candles (at most <see cref="MaxHistoryDays"/>), oldest first.</summary>
    /// <param name="symbol">Any form <see cref="Symbols.ToProductId"/> accepts.</param>
    public async Task<IReadOnlyList<Candle>> GetDailyCandlesAsync(string symbol, int days, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, MaxHistoryDays);
        var productId = Symbols.ToProductId(symbol);

        // Every product is fetched over the same window and cached once; callers slice it.
        var history = await GetCachedAsync($"candles:{productId}", async () =>
        {
            await _throttle.WaitAsync(ct);
            try
            {
                _logger.LogDebug("Fetching daily candles for {ProductId}", productId);
                return await _coinbase.GetDailyCandlesAsync(productId, _options.HistoryDays, ct);
            }
            finally { _throttle.Release(); }
        });
        return history.Count <= days ? history : history.Skip(history.Count - days).ToList();
    }

    /// <summary>Fear &amp; Greed history, or an empty list if the index is unavailable: the regime still scores without it.</summary>
    public Task<IReadOnlyList<FearGreedReading>> GetFearGreedAsync(int days, CancellationToken ct) =>
        GetCachedAsync($"fng:{days}", async () =>
        {
            try
            {
                return await _fearGreed.GetHistoryAsync(days, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or FormatException
                                           || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                _logger.LogWarning(ex, "Fear & Greed Index unavailable; scoring the regime without it");
                return (IReadOnlyList<FearGreedReading>)[];
            }
        });

    public async Task<MarketRegimeReport> GetMarketRegimeAsync(CancellationToken ct)
    {
        var btc = GetDailyCandlesAsync(BenchmarkProductId, _regime.RequiredHistoryDays, ct);
        var fng = GetFearGreedAsync(_regime.RequiredFearGreedDays, ct);
        return MarketRegimeScorer.Evaluate(await btc, await fng, _regime);
    }

    private async Task<T> GetCachedAsync<T>(string key, Func<Task<T>> load)
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null) return cached;
        var value = await load();
        if (_options.CacheMinutes > 0) _cache.Set(key, value, TimeSpan.FromMinutes(_options.CacheMinutes));
        return value;
    }
}
