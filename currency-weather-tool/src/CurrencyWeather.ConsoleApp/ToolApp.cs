using System.Globalization;
using CurrencyWeather.Core.Currency;
using CurrencyWeather.Core.Http;
using CurrencyWeather.Core.Weather;

namespace CurrencyWeather.ConsoleApp;

/// <summary>
/// Runs one command. Results go to <paramref name="output"/>; progress and errors go to
/// <paramref name="error"/>, so results can be piped or saved on their own.
/// </summary>
internal sealed class ToolApp(HttpClient http, TextWriter output, TextWriter error, TimeProvider timeProvider)
{
    public async Task<int> RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        if (CommandParser.IsHelp(args))
        {
            WriteLine(output, CommandParser.HelpText);
            return ExitCodes.Success;
        }

        try
        {
            return await ExecuteAsync(CommandParser.Parse(args), cancellationToken);
        }
        catch (UsageException ex)
        {
            WriteLine(error, $"Error: {ex.Message}");
            WriteLine(error, "Run with --help to see the commands.");
            return ExitCodes.UsageError;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            WriteLine(error, "Cancelled.");
            return ExitCodes.Cancelled;
        }
    }

    private async Task<int> ExecuteAsync(Command command, CancellationToken cancellationToken)
    {
        var api = new ApiClient(http, command.Retry, timeProvider, ReportRetry);
        WriteLine(error, "Fetching... (Ctrl+C to cancel)");

        // Calling an async method starts it. With "brief" both lookups are now in flight together,
        // so the total wait is the slower of the two rather than the sum.
        var lookups = new List<Task<Outcome>>();
        if (command.Convert is { } convert)
        {
            lookups.Add(CaptureAsync(ConvertAsync(api, convert, cancellationToken)));
        }

        if (command.Weather is { } weather)
        {
            lookups.Add(CaptureAsync(GetWeatherAsync(api, weather, cancellationToken)));
        }

        var outcomes = await Task.WhenAll(lookups);

        foreach (var outcome in outcomes)
        {
            if (outcome.Failure is null)
            {
                WriteLine(output, outcome.Text);
            }
            else
            {
                WriteLine(error, $"Error: {outcome.Failure.Message}");
            }
        }

        return ExitCodeFor(outcomes);
    }

    private static async Task<string> ConvertAsync(
        ApiClient api, ConvertRequest request, CancellationToken cancellationToken) =>
        Formatter.Format(await new CurrencyService(api)
            .ConvertAsync(request.Amount, request.From, request.To, cancellationToken));

    private static async Task<string> GetWeatherAsync(
        ApiClient api, WeatherRequest request, CancellationToken cancellationToken) =>
        Formatter.Format(await new WeatherService(api)
            .GetCurrentAsync(request.City, request.CountryCode, cancellationToken));

    /// <summary>Turns a failure into a value, so one failed lookup does not hide the other's result.</summary>
    private static async Task<Outcome> CaptureAsync(Task<string> lookup)
    {
        try
        {
            return new Outcome(await lookup, null);
        }
        catch (ApiException ex)
        {
            return new Outcome(string.Empty, ex);
        }
    }

    // A service failure outranks "not found", because running again may fix it.
    private static int ExitCodeFor(Outcome[] outcomes)
    {
        var failures = outcomes.Select(o => o.Failure).OfType<ApiException>().ToList();
        if (failures.Count == 0)
        {
            return ExitCodes.Success;
        }

        return failures.Any(f => f.Kind != ApiErrorKind.NotFound)
            ? ExitCodes.ServiceFailure
            : ExitCodes.NotFound;
    }

    private void ReportRetry(RetryNotice notice) =>
        WriteLine(error, string.Create(
            CultureInfo.InvariantCulture,
            $"{notice.Reason} Retry {notice.Retry} of {notice.MaxRetries} in {notice.Delay.TotalSeconds:0.#} s..."));

    // Deliberately synchronous: a line of console text is instant, and no other work is waiting
    // for this thread. Being a plain void method also keeps the choice in one place.
    private static void WriteLine(TextWriter writer, string text) => writer.WriteLine(text);

    private sealed record Outcome(string Text, ApiException? Failure);
}
