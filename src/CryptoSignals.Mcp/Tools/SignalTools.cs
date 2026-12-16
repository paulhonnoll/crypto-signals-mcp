using System.ComponentModel;
using CryptoSignals.Core;
using CryptoSignals.Core.Fibonacci;
using CryptoSignals.Core.Indicators;
using CryptoSignals.Core.Ranking;
using CryptoSignals.Mcp.MarketData;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace CryptoSignals.Mcp.Tools;

/// <summary>
/// Read-only market-analysis tools. Every tool fetches public daily data, computes in-process, and returns JSON.
/// Nothing here places orders or needs an account. Defaults and limits come from <see cref="ToolOptions"/>.
/// </summary>
[McpServerToolType]
public static class SignalTools
{
    private const string SymbolHelp = "Crypto symbol or pair, e.g. 'BTC', 'eth', 'SOLUSD' or 'ETH-BTC'. A bare ticker is quoted in USD.";

    [McpServerTool(Name = "get_market_regime", ReadOnly = true, Idempotent = true),
     Description("""
        Assess the overall crypto market regime from the benchmark's (BTC by default) daily prices and the Fear & Greed Index.
        Returns: healthScore/health (slow macro trend: Bear, Accumulation, Bull, Mania);
        transitionScore/transition (fast checklist of trend, momentum, volatility, breakout and sentiment conditions);
        transitionQualityScore (how hard-to-fake the move is); transitionVelocity (change vs the score's recent days);
        isBullTransition (all turn conditions met at once); plus the underlying averages, momentum and volatility.
        Use this first to frame any question about whether now is a good time to be in crypto.
        """)]
    public static async Task<string> GetMarketRegime(MarketDataService data, CancellationToken ct) =>
        Json.Serialize(await Call(() => data.GetMarketRegimeAsync(ct)));

    [McpServerTool(Name = "get_indicators", ReadOnly = true, Idempotent = true),
     Description("""
        Technical indicators for one crypto asset as of its latest daily candle: SMA50/200, EMA20/50, RSI14,
        ATR14 (and as % of price), 30-day annualised volatility, 7/30/90-day momentum (%), prior 20/50-day highs and
        whether today broke above them, 30-day return vs the benchmark (BTC by default) in percentage points,
        and 30-day average dollar volume.
        """)]
    public static async Task<string> GetIndicators(
        MarketDataService data,
        [Description(SymbolHelp)] string symbol,
        CancellationToken ct)
    {
        var productId = ProductId(symbol);
        return Json.Serialize(await Call(() => SnapshotAsync(data, productId, ct)));
    }

    [McpServerTool(Name = "rank_assets", ReadOnly = true, Idempotent = true),
     Description("""
        Rank several crypto assets against each other. Each asset gets percentile scores (0-100, within this set)
        for 30-day momentum, relative strength vs the benchmark and liquidity, combined with the market health score
        into a weighted composite; the weights used are returned with the result. Highest composite ranks first.
        Symbols that cannot be found are listed under 'skipped' instead of failing the whole request.
        """)]
    public static async Task<string> RankAssets(
        MarketDataService data,
        IOptions<ToolOptions> options,
        IOptions<RankingWeights> weights,
        [Description($"Two or more symbols (the server sets a maximum). {SymbolHelp}")] string[] symbols,
        CancellationToken ct)
    {
        var max = options.Value.MaxRankedAssets;
        var productIds = symbols.Select(ProductId).Distinct().ToList();
        if (productIds.Count < 2 || productIds.Count > max)
            throw new McpException($"Provide between 2 and {max} distinct symbols.");

        var regimeTask = Call(() => data.GetMarketRegimeAsync(ct));
        var results = await Task.WhenAll(productIds.Select(async id =>
        {
            try { return (id, snapshot: await SnapshotAsync(data, id, ct), error: (string?)null); }
            catch (UnknownSymbolException ex) { return (id, snapshot: (IndicatorSnapshot?)null, error: ex.Message); }
        }));

        var regime = await regimeTask;
        var ranked = CrossSectionalRanker.Rank(
            results.Where(r => r.snapshot is not null).Select(r => r.snapshot!).ToList(),
            regime.HealthScore,
            weights.Value);

        return Json.Serialize(new
        {
            marketHealthScore = regime.HealthScore,
            marketHealth = regime.Health,
            weights = weights.Value,
            ranked,
            skipped = results.Where(r => r.error is not null).Select(r => new { symbol = r.id, reason = r.error }),
        });
    }

    [McpServerTool(Name = "get_fibonacci_fan", ReadOnly = true, Idempotent = true),
     Description("""
        Fibonacci speed resistance fan for the most recent up-swing of one asset. Finds the lowest low in the lookback
        window and the highest high after it, then projects rays through 38.2%, 50% and 61.8% of that swing.
        Returns each ray's price today and the nearest ray below (support) and above (resistance) the latest close.
        Rising rays often act as support after a rally; closing below the lowest ray suggests the up-move has failed.
        """)]
    public static async Task<string> GetFibonacciFan(
        MarketDataService data,
        IOptions<ToolOptions> options,
        [Description(SymbolHelp)] string symbol,
        [Description("Days of history to search for the swing. Omit for the server default.")] int? lookbackDays = null,
        CancellationToken ct = default)
    {
        var o = options.Value;
        var productId = ProductId(symbol);
        var days = Math.Clamp(lookbackDays ?? o.DefaultFanLookbackDays, o.MinFanLookbackDays, data.MaxHistoryDays);
        var candles = await Call(() => data.GetDailyCandlesAsync(productId, days, ct));

        var fan = FibonacciSpeedFan.Build(candles);
        return fan is null
            ? Json.Serialize(new { symbol = productId, lookbackDays = days, message = "No up-swing found: the lowest low is the latest bar." })
            : Json.Serialize(new { symbol = productId, lookbackDays = days, fan });
    }

    [McpServerTool(Name = "get_price_history", ReadOnly = true, Idempotent = true),
     Description("Daily OHLCV candles for one asset, oldest first. Volume is in units of the base asset. Today's candle is still in progress.")]
    public static async Task<string> GetPriceHistory(
        MarketDataService data,
        IOptions<ToolOptions> options,
        [Description(SymbolHelp)] string symbol,
        [Description("Number of days. Omit for the server default.")] int? days = null,
        CancellationToken ct = default)
    {
        var productId = ProductId(symbol);
        var count = Math.Clamp(days ?? options.Value.DefaultPriceHistoryDays, 1, data.MaxHistoryDays);
        var candles = await Call(() => data.GetDailyCandlesAsync(productId, count, ct));
        return Json.Serialize(new { symbol = productId, candles });
    }

    private static async Task<IndicatorSnapshot> SnapshotAsync(MarketDataService data, string productId, CancellationToken ct)
    {
        var candles = data.GetDailyCandlesAsync(productId, IndicatorCalculator.RecommendedHistoryDays, ct);
        var benchmark = data.GetDailyCandlesAsync(data.BenchmarkProductId, IndicatorCalculator.RecommendedHistoryDays, ct);
        return IndicatorCalculator.Calculate(productId, await candles, await benchmark);
    }

    private static string ProductId(string symbol)
    {
        try { return Symbols.ToProductId(symbol); }
        catch (ArgumentException ex) { throw new McpException(ex.Message); }
    }

    /// <summary>Turn data-source failures into messages the model can act on; anything else is a real bug and propagates.</summary>
    private static async Task<T> Call<T>(Func<Task<T>> action)
    {
        try { return await action(); }
        catch (UnknownSymbolException ex) { throw new McpException($"{ex.Message} Check the ticker, or give an explicit pair such as 'XYZ-USDT'."); }
        catch (HttpRequestException ex) { throw new McpException($"Market data is unavailable right now ({ex.StatusCode?.ToString() ?? ex.Message}). Try again shortly."); }
    }
}
