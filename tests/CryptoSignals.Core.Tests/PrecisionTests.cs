using System.Globalization;

namespace CryptoSignals.Core.Tests;

public class PrecisionTests
{
    [Theory]
    [InlineData("97123.456789", 8, "97123.457")]
    [InlineData("0.0000123456789", 4, "0.00001235")]
    [InlineData("65.480", 8, "65.48")]
    [InlineData("0", 8, "0")]
    public void Rounds_to_significant_digits_without_trailing_zeros(string input, int digits, string expected) =>
        Assert.Equal(expected, Precision.Significant(decimal.Parse(input), digits).ToString(CultureInfo.InvariantCulture));
}
