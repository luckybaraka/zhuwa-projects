using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class ExchangeRateParserTests
{
    [Fact]
    public void ParseRate_RealResponseShape_ReadsRequestedCurrency()
    {
        const string json = """{ "result": "success", "base_code": "GHS", "rates": { "USD": 0.0859, "EUR": 0.08 } }""";

        Assert.Equal(0.0859m, ExchangeRateParser.ParseRate(json, "USD"));
    }

    [Fact]
    public void ParseRate_RateInExponentNotation_ReadsExactDecimal()
    {
        Assert.Equal(0.000012m, ExchangeRateParser.ParseRate("""{ "rates": { "USD": 1.2e-5 } }""", "USD"));
    }

    // Every malformed response must end in FormatException: the app's only failure path.
    [Theory]
    [InlineData("""{ "rates": { "EUR": 0.08 } }""", "not found")]        // currency missing
    [InlineData("""{ "result": "error" }""", "not found")]               // no rates at all
    [InlineData("""{ "rates": [0.08] }""", "not found")]                 // rates is not an object
    [InlineData("""[1, 2, 3]""", "not found")]                           // root is not an object
    [InlineData("""{ "rates": { "USD": "0.08" } }""", "not a positive")] // rate is text
    [InlineData("""{ "rates": { "USD": null } }""", "not a positive")]
    [InlineData("""{ "rates": { "USD": 0 } }""", "not a positive")]      // would crash the conversion
    [InlineData("""{ "rates": { "USD": -0.08 } }""", "not a positive")]
    [InlineData("""{ "rates": { "USD": 1e40 } }""", "not a positive")]   // too big for decimal
    [InlineData("not json", "not valid JSON")]
    [InlineData("", "not valid JSON")]
    [InlineData("<html>Sign in to Wi-Fi</html>", "not valid JSON")]
    public void ParseRate_UnusableResponse_ThrowsFormatException(string json, string expectedMessagePart)
    {
        var ex = Assert.Throws<FormatException>(() => ExchangeRateParser.ParseRate(json, "USD"));

        Assert.Contains(expectedMessagePart, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseRate_CurrencyCodeCaseDiffers_IsNotFound()
    {
        // The API uses upper-case codes; matching is exact, so callers must pass "USD".
        Assert.Throws<FormatException>(() => ExchangeRateParser.ParseRate("""{ "rates": { "USD": 1 } }""", "usd"));
    }
}
