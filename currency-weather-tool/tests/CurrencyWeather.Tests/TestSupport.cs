using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Time.Testing;

namespace CurrencyWeather.Tests;

/// <summary>Stands in for the network: HttpClient is real, only the wire is replaced.</summary>
internal sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    private readonly ConcurrentQueue<Uri> _requests = new();

    public IReadOnlyList<Uri> Requests => [.. _requests];

    /// <summary>Plays the steps in order; the last one repeats.</summary>
    public static FakeHandler Sequence(params Func<HttpResponseMessage>[] steps)
    {
        var next = 0;
        return new FakeHandler((_, _) =>
            Task.FromResult(steps[Math.Min(next++, steps.Length - 1)]()));
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _requests.Enqueue(request.RequestUri!);
        return respond(request, cancellationToken);
    }
}

internal static class Http
{
    public const string Rates =
        """{"result":"success","time_last_update_unix":1797292951,"rates":{"USD":1,"KES":129.25,"BTC":0.00001}}""";

    public const string Nairobi =
        """{"results":[{"name":"Nairobi","latitude":-1.28333,"longitude":36.81667,"country":"Kenya","admin1":"Nairobi County"}]}""";

    public const string Forecast =
        """{"current":{"time":"2026-12-15T18:15","temperature_2m":23.0,"relative_humidity_2m":51,"apparent_temperature":21.3,"wind_speed_10m":16.2,"weather_code":0}}""";

    public static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    /// <summary>Answers each of the three real endpoints with a good response.</summary>
    public static HttpResponseMessage Healthy(Uri uri) => uri.Host switch
    {
        "open.er-api.com" => Json(Rates),
        "geocoding-api.open-meteo.com" => Json(Nairobi),
        "api.open-meteo.com" => Json(Forecast),
        _ => throw new InvalidOperationException($"Unexpected request to {uri}"),
    };

    /// <summary>A server that accepts the request and never answers.</summary>
    public static async Task<HttpResponseMessage> Hang(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("Unreachable");
    }
}

internal static class FakeTimeExtensions
{
    /// <summary>Moves the fake clock until the task ends, so no test really waits for a timeout.</summary>
    public static async Task<T> RunAsync<T>(this FakeTimeProvider time, Task<T> task)
    {
        for (var i = 0; i < 1000 && !task.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.WhenAny(task, Task.Delay(1));
        }

        return await task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
