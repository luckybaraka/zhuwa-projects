using System.Net;
using CurrencyWeather.ConsoleApp;
using Microsoft.Extensions.Time.Testing;

namespace CurrencyWeather.Tests;

/// <summary>Whole-program tests: arguments in; text and exit code out.</summary>
public sealed class ToolAppTests : IDisposable
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeTimeProvider _time = new();

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
    }

    private static FakeHandler Healthy() =>
        new((request, _) => Task.FromResult(Http.Healthy(request.RequestUri!)));

    private static FakeHandler FailingHost(string host, HttpStatusCode status) =>
        new((request, _) => Task.FromResult(
            request.RequestUri!.Host == host ? Http.Status(status) : Http.Healthy(request.RequestUri)));

    private Task<int> Start(FakeHandler handler, string line, CancellationToken token = default) =>
        new ToolApp(
            new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan },
            TextWriter.Synchronized(_output),
            TextWriter.Synchronized(_error),
            _time).RunAsync(line.Split(' ', StringSplitOptions.RemoveEmptyEntries), token);

    private Task<int> Run(FakeHandler handler, string line) => _time.RunAsync(Start(handler, line));

    [Theory]
    [InlineData("")]
    [InlineData("--help")]
    [InlineData("convert -h")]
    public async Task Help_IsShownWithoutUsingTheNetwork(string line)
    {
        var handler = Healthy();

        Assert.Equal(ExitCodes.Success, await Run(handler, line));
        Assert.Contains("Usage:", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Convert_PrintsResultToOutputOnly()
    {
        Assert.Equal(ExitCodes.Success, await Run(Healthy(), "convert 100 USD KES"));

        Assert.StartsWith("100.00 USD = 12,925.00 KES", _output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Fetching", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Convert_TinyResult_IsNotShownAsZero()
    {
        await Run(Healthy(), "convert 1 USD BTC");

        Assert.Contains("= 0.00001 BTC", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Weather_PrintsConditions()
    {
        Assert.Equal(ExitCodes.Success, await Run(Healthy(), "weather Nairobi"));

        Assert.Contains(
            "Nairobi, Nairobi County, Kenya: Clear sky, 23.0 °C", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BadArguments_ReturnUsageErrorWithoutUsingTheNetwork()
    {
        var handler = Healthy();

        Assert.Equal(ExitCodes.UsageError, await Run(handler, "convert lots USD KES"));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ServiceDown_ReportsRetriesThenFails()
    {
        var handler = FailingHost("open.er-api.com", HttpStatusCode.ServiceUnavailable);

        Assert.Equal(ExitCodes.ServiceFailure, await Run(handler, "convert 1 USD KES"));

        Assert.Contains("Retry 2 of 2 in 1 s", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains("Error: ExchangeRate-API", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_output.ToString());
    }

    [Fact]
    public async Task UnknownCurrency_ReturnsNotFound() =>
        Assert.Equal(ExitCodes.NotFound, await Run(Healthy(), "convert 1 USD ZZZ"));

    [Fact]
    public async Task Brief_OneServiceDown_StillPrintsTheOther()
    {
        var handler = FailingHost("api.open-meteo.com", HttpStatusCode.BadRequest);

        Assert.Equal(ExitCodes.ServiceFailure, await Run(handler, "brief 100 USD KES Nairobi"));

        Assert.Contains("12,925.00 KES", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Error: Open-Meteo", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Brief_StartsBothLookupsBeforeEitherFinishes()
    {
        // Each first request waits for the other to arrive; a one-after-the-other version never finishes.
        var rateAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cityAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new FakeHandler(async (request, token) =>
        {
            switch (request.RequestUri!.Host)
            {
                case "open.er-api.com":
                    rateAsked.SetResult();
                    await cityAsked.Task.WaitAsync(token);
                    break;
                case "geocoding-api.open-meteo.com":
                    cityAsked.SetResult();
                    await rateAsked.Task.WaitAsync(token);
                    break;
            }

            return Http.Healthy(request.RequestUri);
        });

        var exitCode = await Start(handler, "brief 100 USD KES Nairobi").WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(ExitCodes.Success, exitCode);
    }

    [Fact]
    public async Task Cancel_StopsBothLookupsAndReturns130()
    {
        using var cts = new CancellationTokenSource();
        var run = Start(new FakeHandler((_, token) => Http.Hang(token)), "brief 100 USD KES Nairobi", cts.Token);

        await cts.CancelAsync();

        Assert.Equal(ExitCodes.Cancelled, await run.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Contains("Cancelled.", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_output.ToString());
    }
}
