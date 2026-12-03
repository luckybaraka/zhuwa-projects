namespace OrderProcessing.Core.Common;

/// <summary>
/// Guard clauses for domain constructors. The validator already refuses bad input, so a
/// guard failing here means a programming error, which is why these throw.
/// </summary>
internal static class Guard
{
    public static string NotBlank(string? value, string paramName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value must not be blank.", paramName)
            : value.Trim();

    public static decimal NotNegative(decimal value, string paramName) =>
        value < 0 ? throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.") : value;

    public static int Positive(int value, string paramName) =>
        value <= 0 ? throw new ArgumentOutOfRangeException(paramName, value, "Value must be positive.") : value;
}
