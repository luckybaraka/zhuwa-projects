namespace CurrencyWeather.Core.Http;

/// <summary>How patient to be with a slow or failing service.</summary>
public sealed record RetryOptions
{
    /// <summary>Time allowed for one attempt, from connecting to the last byte.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Extra attempts after the first one fails.</summary>
    public int MaxRetries { get; init; } = 2;

    /// <summary>Wait before the first retry; doubles for each one after it.</summary>
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The longest wait worth making a person sit through. If a service asks for more
    /// (Retry-After), we report the failure straight away instead.
    /// </summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(10);
}

/// <summary>Tells the UI that a retry is about to happen.</summary>
public sealed record RetryNotice(string Reason, int Retry, int MaxRetries, TimeSpan Delay);
