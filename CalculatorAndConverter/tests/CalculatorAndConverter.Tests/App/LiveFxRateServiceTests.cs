using System.Net;
using CalculatorAndConverter.App;

namespace CalculatorAndConverter.Tests.App;

public class LiveFxRateServiceTests
{
    private static Task<decimal> Fetch(FakeHttpHandler handler, TimeSpan? timeout = null, CancellationToken token = default)
    {
        var http = new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(10) };
        return new LiveFxRateService(http).GetUsdPerGhsAsync(token);
    }

    private static async Task<ExchangeRateUnavailableException> FetchFailure(FakeHttpHandler handler, TimeSpan? timeout = null) =>
        await Assert.ThrowsAsync<ExchangeRateUnavailableException>(() => Fetch(handler, timeout));

    [Fact]
    public async Task GetUsdPerGhsAsync_ValidResponse_ReturnsUsdRate()
    {
        var handler = FakeHttpHandler.Json("""{ "result": "success", "rates": { "USD": 0.084013, "EUR": 0.07 } }""");

        Assert.Equal(0.084013m, await Fetch(handler));
    }

    [Fact]
    public async Task GetUsdPerGhsAsync_AnyCall_RequestsTheGhsEndpointOnce()
    {
        var handler = FakeHttpHandler.Json("""{ "rates": { "USD": 0.08 } }""");

        await Fetch(handler);

        Assert.Equal(new Uri("https://open.er-api.com/v6/latest/GHS"), Assert.Single(handler.Requests));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "HTTP 500")]
    [InlineData(HttpStatusCode.TooManyRequests, "HTTP 429")]
    [InlineData(HttpStatusCode.NotFound, "HTTP 404")]
    public async Task GetUsdPerGhsAsync_ErrorStatus_ReportsTheStatus(HttpStatusCode status, string expected)
    {
        var ex = await FetchFailure(FakeHttpHandler.Status(status));

        Assert.Equal($"the rate service answered with {expected}", ex.Message);
    }

    [Fact]
    public async Task GetUsdPerGhsAsync_NoConnection_ReportsConnectionFailure()
    {
        var handler = FakeHttpHandler.Throwing(new HttpRequestException(HttpRequestError.NameResolutionError));

        var ex = await FetchFailure(handler);

        Assert.Equal("could not connect to the rate service", ex.Message);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task GetUsdPerGhsAsync_ServerNeverAnswers_ReportsTimeout()
    {
        var ex = await FetchFailure(FakeHttpHandler.Hanging(), timeout: TimeSpan.FromMilliseconds(50));

        Assert.Equal("the rate service did not respond in time", ex.Message);
    }

    [Theory]
    [InlineData("<html>Sign in to Wi-Fi</html>")]
    [InlineData("""{ "result": "error", "error-type": "unsupported-code" }""")]
    [InlineData("""{ "rates": { "USD": 0 } }""")]
    public async Task GetUsdPerGhsAsync_UnusableBody_ReportsUnexpectedResponse(string body)
    {
        var ex = await FetchFailure(FakeHttpHandler.Json(body));

        Assert.Equal("the rate service sent an unexpected response", ex.Message);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task GetUsdPerGhsAsync_CallerCancels_ThrowsCancellationNotUnavailable()
    {
        // Cancelling is the caller's choice, not a failure of the service, so it is not wrapped.
        using var cts = new CancellationTokenSource();
        Task<decimal> fetch = Fetch(FakeHttpHandler.Hanging(), token: cts.Token);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);
    }
}
