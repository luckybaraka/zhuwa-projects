using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class CurrencyConverterTests
{
    [Theory]
    [InlineData(100, 0.065, 6.5)]
    [InlineData(0, 0.065, 0)]
    [InlineData(50, 0.1, 5)]
    [InlineData(0.01, 0.0859, 0.000859)]
    public void GhsToUsd_ValidAmountAndRate_MultipliesExactly(decimal amount, decimal rate, decimal expected)
    {
        Assert.Equal(expected, CurrencyConverter.GhsToUsd(amount, rate));
    }

    [Fact]
    public void GhsToUsd_NegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => CurrencyConverter.GhsToUsd(-1, 0.065m));

        Assert.Equal("amountGhs", ex.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.5)]
    public void GhsToUsd_ZeroOrNegativeRate_ThrowsArgumentOutOfRangeException(decimal rate)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => CurrencyConverter.GhsToUsd(100, rate));

        Assert.Equal("usdPerGhs", ex.ParamName);
    }

    [Fact]
    public void GhsToUsd_ReferenceRate_Converts100GhsTo8Point59Usd()
    {
        Assert.Equal(8.59m, CurrencyConverter.GhsToUsd(100, CurrencyConverter.ReferenceUsdPerGhs));
    }
}
