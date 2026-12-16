using System.Diagnostics.CodeAnalysis;

namespace CurrencyWeather.Core.Currency;

/// <summary>Three letters, upper case (ISO 4217 shape). Whether it exists is the API's call.</summary>
public sealed record CurrencyCode
{
    private CurrencyCode(string value) => Value = value;

    public string Value { get; }

    public static bool TryParse(string? text, [NotNullWhen(true)] out CurrencyCode? code)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        code = trimmed.Length == 3 && trimmed.All(char.IsAsciiLetter)
            ? new CurrencyCode(trimmed.ToUpperInvariant())
            : null;
        return code is not null;
    }

    public override string ToString() => Value;
}
