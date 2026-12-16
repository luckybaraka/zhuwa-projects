using CurrencyWeather.ConsoleApp;

namespace CurrencyWeather.Tests;

public sealed class CommandParserTests
{
    private static Command Parse(string line) => CommandParser.Parse(line.Split(' '));

    [Fact]
    public void Parse_Convert_ReadsAmountAndCurrencies()
    {
        var command = Parse("convert 99.50 usd kes");

        Assert.Equal(99.50m, command.Convert!.Amount);
        Assert.Equal("USD", command.Convert.From.Value);
        Assert.Equal("KES", command.Convert.To.Value);
        Assert.Null(command.Weather);
    }

    [Fact]
    public void Parse_Weather_JoinsCityWordsAndReadsOptionsAnywhere()
    {
        var command = Parse("--timeout 3 weather New --country us York --retries 0");

        Assert.Equal(new WeatherRequest("New York", "US"), command.Weather);
        Assert.Equal(TimeSpan.FromSeconds(3), command.Retry.AttemptTimeout);
        Assert.Equal(0, command.Retry.MaxRetries);
        Assert.Null(command.Convert);
    }

    [Fact]
    public void Parse_Brief_ReadsBoth()
    {
        var command = Parse("brief 5 EUR USD Addis Ababa");

        Assert.Equal(5m, command.Convert!.Amount);
        Assert.Equal("Addis Ababa", command.Weather!.City);
    }

    [Theory]
    [InlineData("dance", "Unknown command")]
    [InlineData("convert 5 USD", "needs an amount")]
    [InlineData("convert 5 USD KES extra", "needs an amount")]
    [InlineData("convert abc USD KES", "positive number")]
    [InlineData("convert 0 USD KES", "positive number")]
    [InlineData("convert -5 USD KES", "positive number")]
    [InlineData("convert 1,5 USD KES", "positive number")]
    [InlineData("convert 1000000000001 USD KES", "positive number")]
    [InlineData("convert 5 DOLLARS KES", "not a currency code")]
    [InlineData("convert 5 USD KES --country KE", "only applies")]
    [InlineData("weather", "needs a city")]
    [InlineData("weather X", "two characters")]
    [InlineData("brief 5 USD KES", "and a city")]
    [InlineData("weather Nairobi --country Kenya", "two-letter")]
    [InlineData("weather Nairobi --timeout", "needs a value")]
    [InlineData("weather Nairobi --timeout 0", "from 1 to 120")]
    [InlineData("weather Nairobi --retries 6", "from 0 to 5")]
    [InlineData("weather Nairobi --colour", "Unknown option")]
    [InlineData("--retries 1", "No command")]
    public void Parse_InvalidInput_ExplainsTheProblem(string line, string expected)
    {
        var ex = Assert.Throws<UsageException>(() => Parse(line));

        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }
}
