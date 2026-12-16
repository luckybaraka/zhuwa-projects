using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using CurrencyWeather.Core.Http;
using Microsoft.Extensions.Time.Testing;

namespace CurrencyWeather.Tests;

public sealed class ApiClientTests
{
    private static readonly Uri AnyUri = new("https://example.test/data");

    private readonly FakeTimeProvider _time = new();
    private readonly List<RetryNotice> _retries = [];

    private sealed record Payload(int Value);

    private static HttpResponseMessage Good() => Http.Json("""{"value":42}""");

    private Task<Payload> Get(
        HttpMessageHandler handler,
        Uri? uri = null,
        TimeProvider? time = null,
        CancellationToken token = default) =>
        new ApiClient(
            new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan },
            new RetryOptions(),
            time ?? _time,
            _retries.Add).GetAsync<Payload>("the service", uri ?? AnyUri, token);

    private async Task<ApiException> GetFailure(HttpMessageHandler handler) =>
        await Assert.ThrowsAsync<ApiException>(() => _time.RunAsync(Get(handler)));

    [Fact]
    public async Task Get_Success_ReturnsDataWithoutRetrying()
    {
        var handler = FakeHandler.Sequence(Good);

        Assert.Equal(42, (await Get(handler)).Value);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Get_TemporaryStatus_RetriesAndRecovers(HttpStatusCode status)
    {
        var handler = FakeHandler.Sequence(() => Http.Status(status), Good);

        Assert.Equal(42, (await _time.RunAsync(Get(handler))).Value);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Get_NetworkDownThenUp_RetriesAndRecovers()
    {
        var handler = FakeHandler.Sequence(
            () => throw new HttpRequestException(HttpRequestError.ConnectionError), Good);

        Assert.Equal(42, (await _time.RunAsync(Get(handler))).Value);
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, "Could not find")]
    [InlineData(HttpRequestError.ConnectionError, "Could not connect")]
    [InlineData(HttpRequestError.SecureConnectionError, "secure connection")]
    [InlineData(HttpRequestError.ResponseEnded, "failed")]
    public async Task Get_NetworkDown_SaysWhatWentWrong(HttpRequestError error, string expected)
    {
        var failure = await GetFailure(FakeHandler.Sequence(() => throw new HttpRequestException(error)));

        Assert.Equal(ApiErrorKind.Network, failure.Kind);
        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_KeepsFailing_GivesUpAfterMaxRetriesWithGrowingDelays()
    {
        var handler = FakeHandler.Sequence(() => Http.Status(HttpStatusCode.BadGateway));

        var failure = await GetFailure(handler);

        Assert.Equal(ApiErrorKind.ServerError, failure.Kind);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal([500d, 1000d], _retries.Select(r => r.Delay.TotalMilliseconds));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Get_RequestRefused_DoesNotRetry(HttpStatusCode status)
    {
        var handler = FakeHandler.Sequence(() => Http.Status(status));

        Assert.Equal(ApiErrorKind.Rejected, (await GetFailure(handler)).Kind);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("<html>Sign in to Wi-Fi</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"value":"text"}""")]
    public async Task Get_UnexpectedBody_IsInvalidResponseAndNotRetried(string body)
    {
        var handler = FakeHandler.Sequence(() => Http.Json(body));

        Assert.Equal(ApiErrorKind.InvalidResponse, (await GetFailure(handler)).Kind);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Get_RetryAfterSeconds_IsHonoured()
    {
        var handler = FakeHandler.Sequence(() => Busy(new(TimeSpan.FromSeconds(7))), Good);

        await _time.RunAsync(Get(handler));

        Assert.Equal(TimeSpan.FromSeconds(7), Assert.Single(_retries).Delay);
    }

    [Fact]
    public async Task Get_RetryAfterDateInThePast_RetriesImmediately()
    {
        var past = _time.GetUtcNow().AddMinutes(-1);
        var handler = FakeHandler.Sequence(() => Busy(new(past)), Good);

        await _time.RunAsync(Get(handler));

        Assert.Equal(TimeSpan.Zero, Assert.Single(_retries).Delay);
    }

    [Fact]
    public async Task Get_RetryAfterTooLong_FailsStraightAway()
    {
        var handler = FakeHandler.Sequence(() => Busy(new(TimeSpan.FromMinutes(20))));

        Assert.Equal(ApiErrorKind.RateLimited, (await GetFailure(handler)).Kind);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Get_NoAnswer_TimesOutEachAttemptAndReportsTimeoutNotCancellation()
    {
        var handler = new FakeHandler((_, token) => Http.Hang(token));

        var failure = await GetFailure(handler);

        Assert.Equal(ApiErrorKind.Timeout, failure.Kind);
        Assert.Contains("10 s", failure.Message, StringComparison.Ordinal);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Get_CancelledDuringRequest_ThrowsCancellationAndDoesNotRetry()
    {
        using var cts = new CancellationTokenSource();
        var handler = new FakeHandler((_, token) => Http.Hang(token));
        var request = Get(handler, token: cts.Token);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Get_CancelledWhileWaitingToRetry_StopsWithoutAnotherRequest()
    {
        using var cts = new CancellationTokenSource();
        var handler = FakeHandler.Sequence(() => Http.Status(HttpStatusCode.ServiceUnavailable));
        var request = Get(handler, token: cts.Token); // The fake clock never moves, so the wait never ends.

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Single(handler.Requests);
    }

    // The next two use real sockets on this machine, to check how the real handler behaves.

    [Fact]
    public async Task Get_RealSocketRefused_IsNetworkFailure()
    {
        // Port from a listener that has been closed again, so nothing is listening there.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var uri = UriOf(listener);
        listener.Stop();

        var failure = await Assert.ThrowsAsync<ApiException>(
            () => Get(RealHandler(), uri, TimeProvider.System));

        Assert.Equal(ApiErrorKind.Network, failure.Kind);
        Assert.Equal(2, _retries.Count);
    }

    [Fact]
    public async Task Get_RealServerNeverAnswers_CancellationEndsTheRequest()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var cts = new CancellationTokenSource();
        var request = Get(RealHandler(), UriOf(listener), token: cts.Token);
        using var connection = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => request.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private static SocketsHttpHandler RealHandler() => new() { UseProxy = false };

    private static Uri UriOf(TcpListener listener) => new($"http://{listener.LocalEndpoint}/");

    private static HttpResponseMessage Busy(RetryConditionHeaderValue retryAfter)
    {
        var response = Http.Status(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = retryAfter;
        return response;
    }
}
