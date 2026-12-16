# crypto-signals-mcp

[![CI](https://github.com/paulhonnoll/crypto-signals-mcp/actions/workflows/ci.yml/badge.svg)](https://github.com/paulhonnoll/crypto-signals-mcp/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

An [MCP](https://modelcontextprotocol.io) server that gives an AI assistant real technical analysis of the crypto
market: indicators, a market-regime model, cross-asset ranking and Fibonacci speed fans, computed from free public
data. No API keys, no account, no trading.

Ask your assistant things like:

- *"What's the crypto market regime right now, and is anything turning?"*
- *"Rank BTC, ETH, SOL, AVAX and LINK by momentum and relative strength."*
- *"Is SOL oversold? Where are its nearest support levels?"*

and it answers from computed numbers instead of guessing.

## Tools

| Tool | What it returns |
|---|---|
| `get_market_regime` | Health score and label (Bear → Mania), a bear-to-bull transition score, its quality and velocity, a bull-transition flag, and the BTC averages, momentum and volatility behind them |
| `get_indicators` | SMA50/200, EMA20/50, RSI14, ATR14, 30-day volatility, 7/30/90-day momentum, 20/50-day breakouts, return vs BTC, average dollar volume |
| `rank_assets` | A set of assets ranked by a weighted composite of percentile scores; unknown symbols are reported, not fatal |
| `get_fibonacci_fan` | The latest up-swing's speed-fan rays (38.2 / 50 / 61.8%) projected to today, with nearest support and resistance |
| `get_price_history` | Daily OHLCV candles |

Every tool is read-only and idempotent. Symbols are forgiving: `btc`, `BTCUSD`, `eth/usdt` and `SOL-USD` all work.

## Quick start

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/paulhonnoll/crypto-signals-mcp.git
cd crypto-signals-mcp
dotnet publish src/CryptoSignals.Mcp -c Release -o publish
```

This produces `publish/crypto-signals-mcp` (`crypto-signals-mcp.exe` on Windows). Point your MCP host at it.

**Claude Code**

```bash
claude mcp add crypto-signals -- /absolute/path/to/publish/crypto-signals-mcp
```

**Claude Desktop** (`claude_desktop_config.json`)

```json
{
  "mcpServers": {
    "crypto-signals": {
      "command": "/absolute/path/to/publish/crypto-signals-mcp"
    }
  }
}
```

The server speaks MCP over stdio and logs to stderr. Use the published binary rather than `dotnet run`, which writes
build output to stdout and corrupts the protocol stream.

## How it works

```
MCP host ──stdio──▶ SignalTools ──▶ MarketDataService ──▶ Coinbase Exchange (daily candles)
                         │            (5-min cache,     └─▶ alternative.me (Fear & Greed)
                         │             throttled)
                         ▼
                  CryptoSignals.Core  (pure math: no I/O, no state)
                  ├─ Indicators   TechnicalIndicators, IndicatorCalculator
                  ├─ Regime       MarketRegimeScorer
                  ├─ Ranking      CrossSectionalRanker
                  └─ Fibonacci    FibonacciSpeedFan
```

All analysis lives in `CryptoSignals.Core`, a dependency-free library of static functions over candle series. The
server only fetches data, caches it, and shapes results. That split is what makes the math straightforward to test.

### Market regime

BTC is the bellwether. Three readings come out of its daily closes plus the Fear & Greed Index:

- **Health score (0-100), slow.** Price vs the 200-day SMA (45 points, -20% → 0, +20% → full), 30-day momentum
  (40 points, -30% → 0, +30% → full) and Fear & Greed (15 points). Bands: Bear < 30 ≤ Accumulation < 55 ≤ Bull < 80 ≤ Mania.
- **Transition score (0-100), fast.** A checklist of conditions that tend to line up when a market turns: price above
  EMA50, EMA100 and SMA200 (30); positive 7/30/90-day momentum (20); 30-day volatility expanding past 90-day (20);
  20- and 50-day breakouts (20); EMA20 > EMA50 > EMA100 (10); sentiment above 50 and improving (10).
- **Quality and velocity.** Quality re-weighs only the hard-to-fake parts of the move (volatility, breakouts,
  alignment, acceleration). Velocity compares today's transition score with its own recent days. The scorer re-scores
  those prior days from the same candles, so it needs no stored history.

`isBullTransition` fires only when the score, velocity, volatility expansion and a breakout all agree.

### Ranking

Each factor becomes a percentile within the set you ask about (ties share a rank, gaps count as neutral). The
composite is a weighted sum of momentum, relative strength vs BTC, market health and liquidity. The scores answer
"how does this asset compare with the others", not "is this asset good in absolute terms".

### Indicator conventions

- RSI and ATR use Wilder's smoothing.
- EMAs are seeded with the SMA of their first period.
- Volatility is the annualised sample standard deviation of daily log returns over 365 days, because crypto trades
  every day.
- Breakouts compare today with the *prior* N days, so today's own high cannot block its breakout.
- Relative strength is a difference in returns, in percentage points. A ratio breaks down when the benchmark's
  return is near zero or negative.

## Configuration

Everything tunable lives in [`src/CryptoSignals.Mcp/appsettings.json`](src/CryptoSignals.Mcp/appsettings.json) under
`CryptoSignals`, and every setting is validated at startup. Override any value with an environment variable, using
`__` as the separator:

```bash
CryptoSignals__MarketData__CacheMinutes=1
CryptoSignals__Ranking__Momentum=0.5
CryptoSignals__Ranking__Liquidity=0
```

| Section | Settings |
|---|---|
| `Coinbase`, `FearGreed` | `BaseUrl`, `TimeoutSeconds`, `ConnectionLifetimeMinutes`; Coinbase also `MaxCandlesPerRequest` |
| `MarketData` | `HistoryDays` fetched per symbol, `CacheMinutes`, `MaxConcurrentRequests`, `BenchmarkSymbol` |
| `Tools` | `MaxRankedAssets`, `DefaultFanLookbackDays`, `MinFanLookbackDays`, `DefaultPriceHistoryDays` |
| `Ranking` | `Momentum`, `RelativeStrength`, `Regime`, `Liquidity` weights (must sum to 1), `NeutralScore` |
| `Regime` | `VolatilityExpansionThreshold`, `VelocityLookbackDays`, `FearGreedTrendDays`, `BullTransitionMinScore`, `BullTransitionMinVelocity` |

## Development

```bash
dotnet build
dotnet test
```

```
src/CryptoSignals.Core      analysis library (no dependencies)
src/CryptoSignals.Mcp       MCP server: data clients, cache, tools
tests/CryptoSignals.Core.Tests
```

The tests check the math against hand-computed values: Wilder RSI on a 4-bar series, the sample-volatility formula,
fan ray projections, percentile ties, and the regime score at its boundaries.

## Data sources

- Daily candles: [Coinbase Exchange public market data](https://docs.cdp.coinbase.com/exchange/reference/exchangerestapi_getproductcandles)
- Sentiment: [Crypto Fear & Greed Index](https://alternative.me/crypto/fear-and-greed-index/) by alternative.me

Both are free and need no key. Please respect their rate limits; the server caches and throttles for that reason.

## Disclaimer

This is an analysis tool, not financial advice. Its scores describe price behaviour; they do not predict it.

## License

[MIT](LICENSE)
