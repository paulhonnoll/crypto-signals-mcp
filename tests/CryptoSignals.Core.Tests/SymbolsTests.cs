namespace CryptoSignals.Core.Tests;

public class SymbolsTests
{
    [Theory]
    [InlineData("btc", "BTC-USD")]
    [InlineData(" BTC ", "BTC-USD")]
    [InlineData("BTCUSD", "BTC-USD")]
    [InlineData("ethusdt", "ETH-USDT")]
    [InlineData("SOLUSDC", "SOL-USDC")]
    [InlineData("eth/btc", "ETH-BTC")]
    [InlineData("ETH-BTC", "ETH-BTC")]
    [InlineData("STETH", "STETH-USD")]  // a ticker, not ST quoted in ETH
    [InlineData("USDC", "USDC-USD")]
    public void Normalises_to_exchange_product_ids(string input, string expected) =>
        Assert.Equal(expected, Symbols.ToProductId(input));

    [Theory]
    [InlineData("")]
    [InlineData("A-B-C")]
    public void Rejects_malformed_symbols(string input) =>
        Assert.ThrowsAny<ArgumentException>(() => Symbols.ToProductId(input));
}
