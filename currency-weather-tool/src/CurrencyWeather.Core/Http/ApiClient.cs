using System.Net;
using System.Text.Json;

namespace CurrencyWeather.Core.Http;

/// <summary>
/// Gets JSON over HTTP. Every network concern lives here (timeout, retry, cancellation,
/// translating failures), so the currency and weather services only deal with data.
/// </summary>
/// <param name="http">
/// Shared client. Its own <see cref="HttpClient.Timeout"/> should be infinite: timeouts are
/// applied per attempt here, so that a slow first attempt does not use up the retries' time.
/// </param>
/// <param name="options">Timeout and retry settings.</param>
/// <param name="timeProvider">Clock for timeouts and delays; tests pass a fake one.</param>
/// <param name="onRetry">Called before each retry. May be called from several requests at once.</param>
public sealed class ApiClient(
    HttpClient http,
    RetryOptions options,
    TimeProvider timeProvider,
    Action<RetryNotice>? onRetry = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <exception cref="ApiException">The request failed and retrying did not help.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<T> GetAsync<T>(string service, Uri uri, CancellationToken cancellationToken)
        where T : class
    {
        for (var retry = 1; ; retry++)
        {
            TimeSpan delay;
            try
            {
                return await SendOnceAsync<T>(service, uri, cancellationToken);
            }
            catch (ApiException ex) when (ShouldRetry(ex, retry, out delay))
            {
                onRetry?.Invoke(new RetryNotice(ex.Message, retry, options.MaxRetries, delay));
            }

            await Task.Delay(delay, timeProvider, cancellationToken);
        }
    }

    private bool ShouldRetry(ApiException failure, int retry, out TimeSpan delay)
    {
        delay = failure.RetryAfter ?? options.BaseDelay * Math.Pow(2, retry - 1);
        return failure.IsTransient && retry <= options.MaxRetries && delay <= options.MaxDelay;
    }

    private async Task<T> SendOnceAsync<T>(string service, Uri uri, CancellationToken cancellationToken)
        where T : class
    {
        // Two reasons to stop: our timeout, or the caller. Linking them gives HttpClient one token.
        using var timeout = new CancellationTokenSource(options.AttemptTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        byte[] body;
        try
        {
            // The default completion option buffers the body, so the token covers the download too.
            using var response = await http.GetAsync(uri, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw FromStatus(service, response);
            }

            body = await response.Content.ReadAsByteArrayAsync(linked.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The caller did not ask to stop, so this was the timeout: a failure, not a cancellation.
            throw new ApiException(
                ApiErrorKind.Timeout,
                $"{service} did not respond within {options.AttemptTimeout.TotalSeconds:0.#} s.",
                ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(ApiErrorKind.Network, DescribeNetworkFailure(service, ex), ex);
        }

        return Parse<T>(service, body);
    }

    // Deliberately synchronous: the bytes are already in memory, so there is nothing to wait for.
    private static T Parse<T>(string service, byte[] body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions)
                ?? throw InvalidResponse(service);
        }
        catch (JsonException ex)
        {
            throw InvalidResponse(service, ex);
        }
    }

    internal static ApiException InvalidResponse(string service, Exception? inner = null) =>
        new(ApiErrorKind.InvalidResponse, $"{service} sent a response this tool does not understand.", inner);

    private ApiException FromStatus(string service, HttpResponseMessage response)
    {
        var status = (int)response.StatusCode;
        return response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => new ApiException(
                ApiErrorKind.RateLimited,
                $"{service} is limiting requests (HTTP 429). Try again later.",
                retryAfter: ReadRetryAfter(response)),
            HttpStatusCode.RequestTimeout => new ApiException(
                ApiErrorKind.Timeout, $"{service} timed out waiting for the request (HTTP 408)."),
            >= HttpStatusCode.InternalServerError => new ApiException(
                ApiErrorKind.ServerError,
                $"{service} is having problems (HTTP {status}).",
                retryAfter: ReadRetryAfter(response)),
            _ => new ApiException(ApiErrorKind.Rejected, $"{service} refused the request (HTTP {status})."),
        };
    }

    // Retry-After is either a number of seconds or a date.
    private TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        var wait = header?.Delta ?? (header?.Date - timeProvider.GetUtcNow());
        return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
    }

    private static string DescribeNetworkFailure(string service, HttpRequestException ex) =>
        ex.HttpRequestError switch
        {
            HttpRequestError.NameResolutionError =>
                $"Could not find {service} on the network. Check your internet connection.",
            HttpRequestError.SecureConnectionError =>
                $"Could not make a secure connection to {service}.",
            HttpRequestError.ConnectionError =>
                $"Could not connect to {service}. Check your internet connection.",
            _ => $"The connection to {service} failed.",
        };
}
