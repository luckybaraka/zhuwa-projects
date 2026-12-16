using System.Globalization;
using CurrencyWeather.Core.Currency;
using CurrencyWeather.Core.Http;

namespace CurrencyWeather.ConsoleApp;

/// <summary>The command line was wrong; the message says how to fix it.</summary>
internal sealed class UsageException(string message) : Exception(message);

/// <summary>Turns arguments into a <see cref="Command"/>. Pure: no console, no network.</summary>
internal static class CommandParser
{
    public const string HelpText = """
        Currency and weather tool

        Usage:
          cwt convert <amount> <from> <to>           Convert money, e.g. convert 100 USD KES
          cwt weather <city>                         Current weather, e.g. weather Nairobi
          cwt brief <amount> <from> <to> <city>      Both, fetched at the same time

        Options:
          --country <code>     Two-letter country for the city, e.g. --country US
          --timeout <seconds>  Time allowed per attempt, 1 to 120 (default 10)
          --retries <count>    Extra attempts after a temporary failure, 0 to 5 (default 2)
          --help               Show this help

        Press Ctrl+C to cancel a request.

        Exit codes: 0 success, 2 wrong usage, 3 network or service failure,
                    4 unknown city or currency, 130 cancelled
        """;

    private const decimal MaxAmount = 1_000_000_000_000m;

    public static bool IsHelp(IReadOnlyList<string> args) =>
        args.Count == 0 || args.Any(arg => arg is "--help" or "-h");

    /// <exception cref="UsageException">The arguments are not a valid command.</exception>
    public static Command Parse(IReadOnlyList<string> args)
    {
        var words = new List<string>();
        var retry = new RetryOptions();
        string? country = null;

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--country":
                    country = ParseCountry(ValueAfter(args, ref i));
                    break;
                case "--timeout":
                    var seconds = ParseWholeNumber("--timeout", ValueAfter(args, ref i), 1, 120);
                    retry = retry with { AttemptTimeout = TimeSpan.FromSeconds(seconds) };
                    break;
                case "--retries":
                    var retries = ParseWholeNumber("--retries", ValueAfter(args, ref i), 0, 5);
                    retry = retry with { MaxRetries = retries };
                    break;
                case var option when option.StartsWith("--", StringComparison.Ordinal):
                    throw new UsageException($"Unknown option '{option}'.");
                default:
                    words.Add(args[i]);
                    break;
            }
        }

        return words switch
        {
            ["convert", _, _, _] when country is not null =>
                throw new UsageException("--country only applies to 'weather' and 'brief'."),
            ["convert", var amount, var from, var to] =>
                new Command(ParseConvert(amount, from, to), null, retry),
            ["convert", ..] =>
                throw new UsageException("'convert' needs an amount and two currencies, e.g. convert 100 USD KES."),
            ["weather", _, ..] =>
                new Command(null, ParseWeather(words.Skip(1), country), retry),
            ["weather"] =>
                throw new UsageException("'weather' needs a city, e.g. weather Nairobi."),
            ["brief", var amount, var from, var to, _, ..] =>
                new Command(ParseConvert(amount, from, to), ParseWeather(words.Skip(4), country), retry),
            ["brief", ..] =>
                throw new UsageException(
                    "'brief' needs an amount, two currencies and a city, e.g. brief 100 USD KES Nairobi."),
            [var other, ..] => throw new UsageException($"Unknown command '{other}'."),
            [] => throw new UsageException("No command given."),
        };
    }

    private static string ValueAfter(IReadOnlyList<string> args, ref int index)
    {
        var option = args[index];
        index++;
        return index < args.Count ? args[index] : throw new UsageException($"{option} needs a value.");
    }

    private static int ParseWholeNumber(string option, string text, int min, int max) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value >= min && value <= max
            ? value
            : throw new UsageException($"{option} must be a whole number from {min} to {max}, not '{text}'.");

    private static string ParseCountry(string text) =>
        text.Length == 2 && text.All(char.IsAsciiLetter)
            ? text.ToUpperInvariant()
            : throw new UsageException($"--country must be a two-letter code such as KE, not '{text}'.");

    private static ConvertRequest ParseConvert(string amountText, string fromText, string toText)
    {
        // A dot is the decimal separator and commas are refused: "1,5" could mean 1.5 or 15.
        if (!decimal.TryParse(
                amountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount is <= 0 or > MaxAmount)
        {
            throw new UsageException(
                $"The amount must be a positive number up to one trillion, such as 100 or 99.50, not '{amountText}'.");
        }

        return new ConvertRequest(amount, ParseCurrency(fromText), ParseCurrency(toText));
    }

    private static CurrencyCode ParseCurrency(string text) =>
        CurrencyCode.TryParse(text, out var code)
            ? code
            : throw new UsageException($"'{text}' is not a currency code. Use three letters, such as USD.");

    // Joining the words means "weather New York" works without quotes.
    private static WeatherRequest ParseWeather(IEnumerable<string> cityWords, string? country)
    {
        var city = string.Join(' ', cityWords).Trim();
        return city.Length >= 2
            ? new WeatherRequest(city, country)
            : throw new UsageException("The city name must have at least two characters.");
    }
}
