using System.Globalization;

namespace CalculatorAndConverter.Core;

// Turns what the user typed into a number. Pure functions, so every rule is unit tested.
//
// The rules are the same on every machine: '.' is the decimal point and ',' is refused,
// because "1,5" means 1.5 in some countries and 15 in others. Before this class existed the
// app used the machine's culture, so "1.5" could be read as 15 on a German-language PC.
public static class NumberParser
{
    private const NumberStyles Plain =
        NumberStyles.AllowLeadingWhite
        | NumberStyles.AllowTrailingWhite
        | NumberStyles.AllowLeadingSign
        | NumberStyles.AllowDecimalPoint;

    // Also refuses "NaN", "Infinity" and numbers too large for a double (such as 1e999),
    // which double.TryParse would otherwise accept.
    public static bool TryParseNumber(string? text, out double value)
    {
        return double.TryParse(text, Plain | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    public static bool TryParsePositiveDecimal(string? text, out decimal value)
    {
        return decimal.TryParse(text, Plain, CultureInfo.InvariantCulture, out value)
            && value > 0;
    }
}
