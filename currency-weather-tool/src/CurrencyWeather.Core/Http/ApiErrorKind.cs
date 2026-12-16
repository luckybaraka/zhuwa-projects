namespace CurrencyWeather.Core.Http;

/// <summary>Why a lookup failed, in terms the caller can act on.</summary>
public enum ApiErrorKind
{
    /// <summary>No usable connection: DNS, refused, reset, TLS.</summary>
    Network,

    /// <summary>The service did not answer within the per-attempt timeout.</summary>
    Timeout,

    /// <summary>The service answered 5xx.</summary>
    ServerError,

    /// <summary>The service answered 429.</summary>
    RateLimited,

    /// <summary>The service refused the request (any other non-success status).</summary>
    Rejected,

    /// <summary>The service answered, but not with the data we expect.</summary>
    InvalidResponse,

    /// <summary>The service works, but does not know this currency or city.</summary>
    NotFound,
}
