using System.Globalization;
using CalculatorAndConverter.App;
using static CalculatorAndConverter.Tests.App.Typed;

namespace CalculatorAndConverter.Tests.App;

// Whole sessions: the test types the user's answers and reads what appeared on screen.
// The session ends when the scripted input runs out, as if the user pressed Ctrl+Z.
public class ConsoleAppTests
{
    private static async Task<string> Session(IExchangeRateSource rates, params string[] typed)
    {
        using var input = new StringReader(Keystrokes(typed));
        using var screen = new StringWriter();

        await new ConsoleApp(input, screen, rates).RunAsync();

        return screen.ToString();
    }

    private static Task<string> Session(params string[] typed) =>
        Session(FakeRateSource.Returning(0.08m), typed);

    [Fact]
    public async Task RunAsync_ExitChosen_SaysGoodbyeAndStops()
    {
        string screen = await Session("4", "this line is never read");

        Assert.StartsWith("=== Calculator & Unit Converter ===", screen, StringComparison.Ordinal);
        Assert.EndsWith($"Goodbye!{Environment.NewLine}", screen, StringComparison.Ordinal);
        Assert.Single(screen.Split("Main menu")[1..]);
    }

    [Fact]
    public async Task RunAsync_InputClosedAtMenu_EndsCleanly()
    {
        string screen = await Session();

        Assert.EndsWith($"Goodbye!{Environment.NewLine}", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_InputClosedMidCalculation_EndsCleanly()
    {
        string screen = await Session("1", "1", "5");

        Assert.EndsWith($"Goodbye!{Environment.NewLine}", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_AfterAnyTask_ReturnsToMainMenu()
    {
        string screen = await Session("2", "1", "10", "2", "5", "4");

        Assert.Equal(3, screen.Split("Main menu").Length - 1);
    }

    [Theory]
    [InlineData("1", "Result: 3.75")]  // add
    [InlineData("2", "Result: -0.75")] // subtract
    [InlineData("3", "Result: 3.375")] // multiply
    [InlineData("4", "Result: 0.6666666667")] // divide, rounded for display
    public async Task Calculator_TwoNumbers_ShowsResult(string operation, string expected)
    {
        string screen = await Session("1", operation, "1.5", "2.25", "");

        Assert.Contains(expected, screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Calculator_DivideByZero_ShowsMessageInsteadOfCrashing()
    {
        string screen = await Session("1", "4", "8", "0", "");

        Assert.Contains("Cannot divide by zero.", screen, StringComparison.Ordinal);
        Assert.DoesNotContain("Result:", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Calculator_Overflow_ShowsMessageInsteadOfInfinity()
    {
        string screen = await Session("1", "3", "1e308", "10", "");

        Assert.Contains("The result is too large to calculate.", screen, StringComparison.Ordinal);
        Assert.DoesNotContain("∞", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Calculator_BackChosen_ReadsNoNumbers()
    {
        string screen = await Session("1", "6");

        Assert.DoesNotContain("Enter the numbers", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expression_FloatingPointNoise_IsRoundedForDisplay()
    {
        string screen = await Session("1", "5", "0.1 + 0.2");

        Assert.Contains("= 0.3" + Environment.NewLine, screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expression_InvalidThenValid_ExplainsAndAsksAgain()
    {
        string screen = await Session("1", "5", "2 +", "1 / 0", "2 * (3 + 4)");

        Assert.Contains("Expected a number but the expression ended early.", screen, StringComparison.Ordinal);
        Assert.Contains("Cannot divide by zero.", screen, StringComparison.Ordinal);
        Assert.Equal(2, screen.Split("Please try again, or leave it blank to go back.").Length - 1);
        Assert.Contains("= 14", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expression_BlankLine_GoesBackWithoutAnError()
    {
        string screen = await Session("1", "5", "   ");

        Assert.DoesNotContain("Please try again", screen, StringComparison.Ordinal);
        Assert.Equal(2, screen.Split("Main menu").Length - 1);
    }

    [Theory]
    [InlineData("1", "10", "10 km = 6.2137 miles")]
    [InlineData("2", "1", "1 miles = 1.6093 km")]
    [InlineData("3", "37", "37 C = 98.6 F")]
    [InlineData("4", "-40", "-40 F = -40 C")]
    public async Task UnitConverter_EachConversion_ShowsResult(string conversion, string typed, string expected)
    {
        string screen = await Session("2", conversion, typed);

        Assert.Contains(expected, screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Currency_BuiltInRate_ConvertsWithoutFetching()
    {
        var rates = FakeRateSource.Returning(999m);

        string screen = await Session(rates, "3", "100", "2");

        Assert.Contains("100.00 GHS = 8.59 USD  (rate: 1 GHS = 0.0859 USD)", screen, StringComparison.Ordinal);
        Assert.Equal(0, rates.Calls);
    }

    [Fact]
    public async Task Currency_OwnRate_UsesTypedRate()
    {
        string screen = await Session("3", "50", "3", "0.1");

        Assert.Contains("50.00 GHS = 5.00 USD  (rate: 1 GHS = 0.1 USD)", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Currency_LiveRateAvailable_UsesIt()
    {
        var rates = FakeRateSource.Returning(0.084013m);

        string screen = await Session(rates, "3", "100", "1");

        Assert.Contains("Live rate: 1 GHS = 0.084013 USD", screen, StringComparison.Ordinal);
        Assert.Contains("100.00 GHS = 8.40 USD", screen, StringComparison.Ordinal);
        Assert.Equal(1, rates.Calls);
    }

    [Fact]
    public async Task Currency_LiveRateUnavailable_FallsBackToBuiltInRate()
    {
        var rates = FakeRateSource.Failing("could not connect to the rate service");

        string screen = await Session(rates, "3", "100", "1");

        Assert.Contains("Could not fetch the live rate (could not connect to the rate service).", screen, StringComparison.Ordinal);
        Assert.Contains("Using the built-in rate instead (0.0859 USD).", screen, StringComparison.Ordinal);
        Assert.Contains("100.00 GHS = 8.59 USD", screen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Currency_UnexpectedErrorFromRateSource_IsNotHidden()
    {
        // Only "rate unavailable" is expected and handled. A bug must surface, not be printed as a
        // network problem the way the old catch (Exception) did.
        var rates = new FakeRateSource(() => throw new InvalidOperationException("bug"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Session(rates, "3", "100", "1"));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public async Task RunAsync_NonEnglishMachine_ReadsAndShowsDotDecimals(string culture)
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            string calculation = await Session("1", "1", "1.5", "1.25", "");
            string currency = await Session("3", "12.50", "2");

            Assert.Contains("Result: 2.75", calculation, StringComparison.Ordinal);
            Assert.Contains("12.50 GHS = 1.07 USD  (rate: 1 GHS = 0.0859 USD)", currency, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
