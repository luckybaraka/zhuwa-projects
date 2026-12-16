namespace CurrencyWeather.Core.Weather;

/// <summary>Current conditions. <see cref="ObservedAt"/> is the local time at the place.</summary>
public sealed record WeatherReport(
    string Place,
    string Conditions,
    double TemperatureC,
    double FeelsLikeC,
    double HumidityPercent,
    double WindKmh,
    DateTime ObservedAt);
