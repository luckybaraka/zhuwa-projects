using System.Globalization;

namespace OrderProcessing.Core.Common;

/// <summary>
/// One place for money arithmetic and formatting. Amounts are <see cref="decimal"/>
/// (never double) and are rounded to cents, half away from zero, whenever a new amount is
/// calculated, so every printed total is exactly the sum of its printed parts.
/// </summary>
public static class Money
{
    public const string Currency = "KES";

    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary><paramref name="percent"/> % of <paramref name="amount"/>, rounded to cents.</summary>
    public static decimal PercentOf(decimal amount, decimal percent) => Round(amount * percent / 100m);

    /// <summary>"KES 1,234.50".</summary>
    public static string Format(decimal amount) =>
        string.Create(CultureInfo.InvariantCulture, $"{Currency} {amount:N2}");

    /// <summary>"1,234.50", for tables whose header already names the currency.</summary>
    public static string FormatPlain(decimal amount) =>
        amount.ToString("N2", CultureInfo.InvariantCulture);
}
