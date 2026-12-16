using System.Globalization;
using System.Text.Json.Serialization;
using CurrencyWeather.Core.Http;

namespace CurrencyWeather.Core.Weather;

/// <summary>Looks up current weather by city name using Open-Meteo (no API key).</summary>
public sealed class WeatherService(ApiClient api)
{
    private const string GeocodingName = "Open-Meteo city search";
    private const string ForecastName = "Open-Meteo";

    private const string CurrentFields =
        "temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code";

    /// <param name="city">City name, as a person would type it.</param>
    /// <param name="countryCode">Optional two-letter country, for names such as Paris or London.</param>
    /// <param name="cancellationToken">Stops the lookup.</param>
    public async Task<WeatherReport> GetCurrentAsync(
        string city, string? countryCode, CancellationToken cancellationToken)
    {
        // One after the other, because the forecast needs the coordinates from the search.
        var place = await FindPlaceAsync(city, countryCode, cancellationToken);

        // Invariant culture: some cultures write -1.28 as -1,28, which the API would misread.
        var coordinates = string.Create(
            CultureInfo.InvariantCulture, $"latitude={place.Latitude}&longitude={place.Longitude}");
        var uri = new Uri(
            $"https://api.open-meteo.com/v1/forecast?{coordinates}&current={CurrentFields}&timezone=auto");
        var response = await api.GetAsync<ForecastResponse>(ForecastName, uri, cancellationToken);

        // A missing number must not be shown as 0 °C, so every field is required.
        if (response.Current is not
            {
                Time: { } time,
                Temperature: { } temperature,
                FeelsLike: { } feelsLike,
                Humidity: { } humidity,
                Wind: { } wind,
                Code: { } code,
            })
        {
            throw ApiClient.InvalidResponse(ForecastName);
        }

        return new WeatherReport(
            Describe(place), WeatherCodes.Describe(code), temperature, feelsLike, humidity, wind, time);
    }

    private async Task<PlaceDto> FindPlaceAsync(
        string city, string? countryCode, CancellationToken cancellationToken)
    {
        var query = $"name={Uri.EscapeDataString(city)}&count=1";
        if (countryCode is not null)
        {
            query += $"&countryCode={Uri.EscapeDataString(countryCode)}";
        }

        var uri = new Uri($"https://geocoding-api.open-meteo.com/v1/search?{query}");
        var response = await api.GetAsync<SearchResponse>(GeocodingName, uri, cancellationToken);

        // No match is HTTP 200 with the "results" property left out.
        var place = response.Results?.FirstOrDefault()
            ?? throw new ApiException(
                ApiErrorKind.NotFound,
                countryCode is null
                    ? $"No city called '{city}' was found. Check the spelling."
                    : $"No city called '{city}' was found in country '{countryCode}'.");

        return place is { Name: not null, Latitude: not null, Longitude: not null }
            ? place
            : throw ApiClient.InvalidResponse(GeocodingName);
    }

    private static string Describe(PlaceDto place) =>
        string.Join(", ", new[] { place.Name, place.Region, place.Country }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Distinct());

    private sealed record SearchResponse(List<PlaceDto>? Results);

    private sealed record PlaceDto(
        string? Name,
        double? Latitude,
        double? Longitude,
        [property: JsonPropertyName("admin1")] string? Region,
        string? Country);

    private sealed record ForecastResponse(CurrentDto? Current);

    private sealed record CurrentDto(
        DateTime? Time,
        [property: JsonPropertyName("temperature_2m")] double? Temperature,
        [property: JsonPropertyName("apparent_temperature")] double? FeelsLike,
        [property: JsonPropertyName("relative_humidity_2m")] double? Humidity,
        [property: JsonPropertyName("wind_speed_10m")] double? Wind,
        [property: JsonPropertyName("weather_code")] int? Code);
}
