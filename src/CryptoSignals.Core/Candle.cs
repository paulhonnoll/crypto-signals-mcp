namespace CryptoSignals.Core;

/// <summary>One daily OHLCV bar. Every series in this library is ordered oldest first.</summary>
/// <param name="Volume">Volume in units of the base asset (e.g. BTC), as exchanges report it.</param>
public sealed record Candle(DateOnly Date, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);
