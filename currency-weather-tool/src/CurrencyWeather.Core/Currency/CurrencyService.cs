using System.Text.Json.Serialization;
using CurrencyWeather.Core.Http;

namespace CurrencyWeather.Core.Currency;

/// <summary>Converts money using the daily rates from open.er-api.com (no API key).</summary>
public sealed class CurrencyService(ApiClient api)
{
    private const string ServiceName = "ExchangeRate-API";

    // Sanity limit for data we do not control. It also keeps Amount * Rate inside decimal's range.
    private const decimal MaxPlausibleRate = 1_000_000_000_000m;

    public async Task<Conversion> ConvertAsync(
        decimal amount, CurrencyCode from, CurrencyCode to, CancellationToken cancellationToken)
    {
        var uri = new Uri($"https://open.er-api.com/v6/latest/{from}");
        var response = await api.GetAsync<RatesResponse>(ServiceName, uri, cancellationToken);

        // This API reports an unknown currency as HTTP 200 with an error in the body.
        if (response.ErrorType == "unsupported-code")
        {
            throw UnknownCurrency(from);
        }

        if (response.Result != "success" || response.Rates is null || response.UpdatedUnix is null)
        {
            throw ApiClient.InvalidResponse(ServiceName);
        }

        if (!response.Rates.TryGetValue(to.Value, out var rate))
        {
            throw UnknownCurrency(to);
        }

        if (rate is <= 0 or > MaxPlausibleRate)
        {
            throw ApiClient.InvalidResponse(ServiceName);
        }

        return new Conversion(
            amount, from, to, rate, DateTimeOffset.UnixEpoch.AddSeconds(response.UpdatedUnix.Value));
    }

    private static ApiException UnknownCurrency(CurrencyCode code) =>
        new(ApiErrorKind.NotFound, $"No exchange rate is available for '{code}'.");

    private sealed record RatesResponse(
        string? Result,
        [property: JsonPropertyName("error-type")] string? ErrorType,
        [property: JsonPropertyName("time_last_update_unix")] uint? UpdatedUnix,
        Dictionary<string, decimal>? Rates);
}
