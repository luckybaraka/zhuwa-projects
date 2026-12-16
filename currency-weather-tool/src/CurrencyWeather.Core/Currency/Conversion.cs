namespace CurrencyWeather.Core.Currency;

/// <summary>A converted amount. <see cref="Result"/> is unrounded; rounding is a display concern.</summary>
public sealed record Conversion(
    decimal Amount,
    CurrencyCode From,
    CurrencyCode To,
    decimal Rate,
    DateTimeOffset RateUpdatedAt)
{
    public decimal Result => Amount * Rate;
}
