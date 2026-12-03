using System.Globalization;
using OrderProcessing.Core.Reporting;
using OrderProcessing.Core.Reporting.Output;

namespace OrderProcessing.ConsoleApp;

/// <summary>The parsed command line.</summary>
internal sealed record CliOptions(
    string InputPath,
    string OutputPath,
    ReportFormat Format,
    int TopCount,
    bool Strict)
{
    public const string DefaultOutputPath = "order-report.txt";
    public const int MaxTopCount = 100;

    public const string Usage = """
        Usage: orders <input.json> [options]

        Reads orders from a JSON file, prices them, and saves a sales report.

        Options:
          -o, --out <path>       Where to save the report (default: order-report.txt).
                                 A .json extension saves JSON; anything else saves text.
          -f, --format <fmt>     Force the format: text or json.
          -t, --top <n>          How many top customers/products to list (default: 5, max: 100).
              --strict           Exit with code 4 if any record was rejected.
          -h, --help             Show this help.

        Exit codes: 0 ok, 1 bad arguments, 2 input file problem, 3 report not saved,
                    4 records rejected (only with --strict).
        """;
}

/// <summary>Result of parsing: options, a request for help, or an error message.</summary>
internal sealed record CliParseResult(CliOptions? Options, bool HelpRequested, string? Error)
{
    public static CliParseResult Ok(CliOptions options) => new(options, false, null);

    public static CliParseResult Help() => new(null, true, null);

    public static CliParseResult Fail(string error) => new(null, false, error);
}

/// <summary>A small hand-written parser; the app has too few options to need a library.</summary>
internal static class CliParser
{
    public static CliParseResult Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? input = null;
        string? output = null;
        ReportFormat? format = null;
        var top = SalesReportBuilder.DefaultTopCount;
        var strict = false;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h" or "--help" or "/?":
                    return CliParseResult.Help();
                case "--strict":
                    strict = true;
                    break;
                case "-o" or "--out":
                    if (!TryValue(args, ref i, out output))
                    {
                        return CliParseResult.Fail($"{arg} needs a file path.");
                    }

                    break;
                case "-f" or "--format":
                    if (!TryValue(args, ref i, out var formatText))
                    {
                        return CliParseResult.Fail($"{arg} needs a value: text or json.");
                    }

                    format = formatText.ToUpperInvariant() switch
                    {
                        "TEXT" or "TXT" => ReportFormat.Text,
                        "JSON" => ReportFormat.Json,
                        _ => null,
                    };
                    if (format is null)
                    {
                        return CliParseResult.Fail($"Unknown format '{formatText}'. Use text or json.");
                    }

                    break;
                case "-t" or "--top":
                    if (!TryValue(args, ref i, out var topText)
                        || !int.TryParse(topText, NumberStyles.None, CultureInfo.InvariantCulture, out top)
                        || top < 1 || top > CliOptions.MaxTopCount)
                    {
                        return CliParseResult.Fail($"{arg} needs a whole number from 1 to {CliOptions.MaxTopCount}.");
                    }

                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        return CliParseResult.Fail($"Unknown option '{arg}'.");
                    }

                    if (input is not null)
                    {
                        return CliParseResult.Fail($"Only one input file can be given (got '{input}' and '{arg}').");
                    }

                    input = arg;
                    break;
            }
        }

        if (input is null)
        {
            return CliParseResult.Fail("No input file given.");
        }

        output ??= format == ReportFormat.Json ? Path.ChangeExtension(CliOptions.DefaultOutputPath, ".json") : CliOptions.DefaultOutputPath;
        return CliParseResult.Ok(new CliOptions(input, output, format ?? ReportFormatters.FromPath(output), top, strict));
    }

    private static bool TryValue(IReadOnlyList<string> args, ref int index, out string value)
    {
        if (index + 1 < args.Count && !string.IsNullOrWhiteSpace(args[index + 1]))
        {
            index++;
            value = args[index];
            return true;
        }

        value = string.Empty;
        return false;
    }
}
