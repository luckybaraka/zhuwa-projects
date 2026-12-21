using System.Net;
using System.Text;
using CalculatorAndConverter.App;

namespace CalculatorAndConverter.Tests.App;

// A rate source that does whatever the test says, and counts how often it was asked.
internal sealed class FakeRateSource(Func<Task<decimal>> getRate) : IExchangeRateSource
{
    public int Calls { get; private set; }

    public static FakeRateSource Returning(decimal rate) => new(() => Task.FromResult(rate));

    public static FakeRateSource Failing(string reason) =>
        new(() => Task.FromException<decimal>(new ExchangeRateUnavailableException(reason)));

    public Task<decimal> GetUsdPerGhsAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return getRate();
    }
}

// Replaces the network under a real HttpClient, so the real request and error paths still run.
internal sealed class FakeHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];

    public static FakeHttpHandler Json(string body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        }));

    public static FakeHttpHandler Status(HttpStatusCode status) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status)));

    public static FakeHttpHandler Throwing(Exception exception) =>
        new((_, _) => Task.FromException<HttpResponseMessage>(exception));

    // A server that accepts the request and never answers.
    public static FakeHttpHandler Hanging() =>
        new(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("Unreachable");
        });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        return respond(request, cancellationToken);
    }
}

internal static class Typed
{
    // Each line ends with its own Enter, so a final "" is a real blank line. (string.Join would
    // drop it: StringReader returns no empty line after a trailing newline.)
    public static string Keystrokes(IEnumerable<string> lines) => string.Concat(lines.Select(line => line + "\n"));
}
