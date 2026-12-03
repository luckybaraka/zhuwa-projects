using OrderProcessing.Core.Reporting.Output;

namespace OrderProcessing.ConsoleApp.Tests;

public class CliParserTests
{
    private static CliOptions Ok(params string[] args)
    {
        var result = CliParser.Parse(args);
        Assert.Null(result.Error);
        return Assert.IsType<CliOptions>(result.Options);
    }

    private static string Fail(params string[] args)
    {
        var result = CliParser.Parse(args);
        Assert.Null(result.Options);
        Assert.False(result.HelpRequested);
        return Assert.IsType<string>(result.Error);
    }

    [Fact]
    public void InputOnly_UsesDefaults()
    {
        var options = Ok("orders.json");

        Assert.Equal(new CliOptions("orders.json", "order-report.txt", ReportFormat.Text, 5, Strict: false), options);
    }

    [Fact]
    public void AllOptions_AreRead()
    {
        var options = Ok("--out", "out/r.txt", "orders.json", "--top", "10", "--strict", "--format", "json");

        Assert.Equal(new CliOptions("orders.json", "out/r.txt", ReportFormat.Json, 10, Strict: true), options);
    }

    [Fact]
    public void ShortOptions_AreRead()
    {
        var options = Ok("orders.json", "-o", "r.txt", "-t", "3", "-f", "TEXT");

        Assert.Equal(("r.txt", 3, ReportFormat.Text), (options.OutputPath, options.TopCount, options.Format));
    }

    [Fact]
    public void JsonExtension_SelectsJsonFormat() =>
        Assert.Equal(ReportFormat.Json, Ok("orders.json", "--out", "report.json").Format);

    [Fact]
    public void JsonFormatWithoutOut_DefaultsToJsonFileName() =>
        Assert.Equal("order-report.json", Ok("orders.json", "--format", "json").OutputPath);

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("/?")]
    public void Help_IsRecognisedAnywhere(string flag) =>
        Assert.True(CliParser.Parse(["orders.json", flag]).HelpRequested);

    [Fact]
    public void NoArguments_Fails() =>
        Assert.Contains("No input file", Fail(), StringComparison.Ordinal);

    [Fact]
    public void TwoInputFiles_Fail() =>
        Assert.Contains("Only one input file", Fail("a.json", "b.json"), StringComparison.Ordinal);

    [Fact]
    public void UnknownOption_Fails() =>
        Assert.Contains("Unknown option '--verbose'", Fail("a.json", "--verbose"), StringComparison.Ordinal);

    [Theory]
    [InlineData("--out")]
    [InlineData("--format")]
    [InlineData("--top")]
    public void OptionWithoutValue_Fails(string option) =>
        Assert.Contains(option, Fail("a.json", option), StringComparison.Ordinal);

    [Fact]
    public void UnknownFormat_Fails() =>
        Assert.Contains("Unknown format 'xml'", Fail("a.json", "--format", "xml"), StringComparison.Ordinal);

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("-5")]
    [InlineData("five")]
    [InlineData("2.5")]
    public void InvalidTop_Fails(string top) =>
        Assert.Contains("1 to 100", Fail("a.json", "--top", top), StringComparison.Ordinal);
}
