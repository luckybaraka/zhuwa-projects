using System.Text.Json;

namespace CalculatorAndConverter.Core;

public static class ExchangeRateParser
{
    // Every way the response can be unusable ends in a FormatException, so callers need one catch.
    // (Before, broken JSON threw JsonException and a non-numeric rate InvalidOperationException.)
    public static decimal ParseRate(string json, string currencyCode)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("The response is not valid JSON.", ex);
        }

        using (document)
        {
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("rates", out JsonElement rates) ||
                rates.ValueKind != JsonValueKind.Object ||
                !rates.TryGetProperty(currencyCode, out JsonElement rate))
            {
                throw new FormatException($"Rate for {currencyCode} was not found in the response.");
            }

            // A rate of zero or less would later make the conversion fail, so it is refused here.
            if (rate.ValueKind != JsonValueKind.Number || !rate.TryGetDecimal(out decimal value) || value <= 0)
                throw new FormatException($"Rate for {currencyCode} is not a positive number.");

            return value;
        }
    }
}
