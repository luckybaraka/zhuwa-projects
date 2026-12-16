using CurrencyWeather.Core.Currency;
using CurrencyWeather.Core.Http;

namespace CurrencyWeather.ConsoleApp;

internal sealed record ConvertRequest(decimal Amount, CurrencyCode From, CurrencyCode To);

internal sealed record WeatherRequest(string City, string? CountryCode);

/// <summary>
/// A valid command line. "convert" sets only <see cref="Convert"/>, "weather" only
/// <see cref="Weather"/>, and "brief" sets both.
/// </summary>
internal sealed record Command(ConvertRequest? Convert, WeatherRequest? Weather, RetryOptions Retry);
