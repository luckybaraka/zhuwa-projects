using System.Globalization;
using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class NumberParserTests
{
    [Theory]
    [InlineData("42", 42)]
    [InlineData("-3.5", -3.5)]
    [InlineData("+2", 2)]
    [InlineData(".25", 0.25)]
    [InlineData("  7  ", 7)]
    [InlineData("1e3", 1000)]
    [InlineData("0", 0)]
    public void TryParseNumber_ValidNumber_ReturnsTrueAndValue(string text, double expected)
    {
        bool parsed = NumberParser.TryParseNumber(text, out double value);

        Assert.True(parsed);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("1,5")]        // ambiguous: 1.5 or 15 depending on the country
    [InlineData("1,000")]      // thousands separators are refused for the same reason
    [InlineData("NaN")]        // double.TryParse accepts these three on its own
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("1e999")]      // too large: would become infinity
    [InlineData("12abc")]
    [InlineData("$5")]
    public void TryParseNumber_NotAFiniteNumber_ReturnsFalse(string? text)
    {
        Assert.False(NumberParser.TryParseNumber(text, out _));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("en-US")]
    public void TryParseNumber_AnyMachineCulture_UsesDotAsDecimalPoint(string culture)
    {
        // The bug this guards against: double.TryParse("1.5") is 15 on a German-language machine.
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            Assert.True(NumberParser.TryParseNumber("1.5", out double value));
            Assert.Equal(1.5, value);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("100", 100)]
    [InlineData("0.01", 0.01)]
    [InlineData(" 250.50 ", 250.50)]
    public void TryParsePositiveDecimal_PositiveAmount_ReturnsTrueAndExactValue(string text, decimal expected)
    {
        bool parsed = NumberParser.TryParsePositiveDecimal(text, out decimal value);

        Assert.True(parsed);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("ten")]
    [InlineData("1,5")]
    [InlineData("1e3")] // exponents make sense for maths, not for typing an amount of money
    public void TryParsePositiveDecimal_ZeroNegativeOrInvalid_ReturnsFalse(string? text)
    {
        Assert.False(NumberParser.TryParsePositiveDecimal(text, out _));
    }
}
