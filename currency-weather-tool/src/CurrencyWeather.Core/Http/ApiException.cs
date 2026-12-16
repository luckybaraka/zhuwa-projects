namespace CurrencyWeather.Core.Http;

/// <summary>
/// The only failure type that leaves the Core project (besides cancellation).
/// <see cref="Exception.Message"/> is written for the end user.
/// </summary>
public sealed class ApiException(
    ApiErrorKind kind,
    string message,
    Exception? innerException = null,
    TimeSpan? retryAfter = null) : Exception(message, innerException)
{
    public ApiErrorKind Kind { get; } = kind;

    /// <summary>How long the service asked us to wait, if it said so.</summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;

    /// <summary>True when the same request might succeed a moment later.</summary>
    public bool IsTransient => Kind is ApiErrorKind.Network
        or ApiErrorKind.Timeout
        or ApiErrorKind.ServerError
        or ApiErrorKind.RateLimited;
}
