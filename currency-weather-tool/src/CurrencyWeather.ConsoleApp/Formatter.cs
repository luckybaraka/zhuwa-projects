using System.Globalization;
using CurrencyWeather.Core.Currency;
using CurrencyWeather.Core.Weather;

namespace CurrencyWeather.ConsoleApp;

/// <summary>Text for the results. The source lines give the credit both free APIs ask for.</summary>
internal static class Formatter
{
    public static string Format(Conversion c) => string.Create(CultureInfo.InvariantCulture, $"""
        {Money(c.Amount)} {c.From} = {Money(c.Result)} {c.To}
          Rate     1 {c.From} = {c.Rate:0.############} {c.To}
          Updated  {c.RateUpdatedAt:yyyy-MM-dd HH:mm} UTC
          Source   Rates By Exchange Rate API (https://www.exchangerate-api.com)
        """);

    public static string Format(WeatherReport w) => string.Create(CultureInfo.InvariantCulture, $"""
        {w.Place}: {w.Conditions}, {w.TemperatureC:0.0} °C
          Feels like  {w.FeelsLikeC:0.0} °C
          Humidity    {w.HumidityPercent:0} %
          Wind        {w.WindKmh:0.0} km/h
          Local time  {w.ObservedAt:yyyy-MM-dd HH:mm}
          Source      Weather data by Open-Meteo.com (https://open-meteo.com)
        """);

    // Two decimals, except below 1 where that could turn a real amount into "0.00".
    private static string Money(decimal value) =>
        value.ToString(value < 1 ? "0.00######" : "#,##0.00", CultureInfo.InvariantCulture);
}
