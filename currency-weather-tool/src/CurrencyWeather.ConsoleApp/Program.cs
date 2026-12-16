using System.Text;
using CurrencyWeather.ConsoleApp;

Console.OutputEncoding = Encoding.UTF8;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    // First Ctrl+C: keep the process alive and let the request stop cleanly.
    // Second Ctrl+C: leave e.Cancel false, so the runtime ends the process as usual.
    if (!cancellation.IsCancellationRequested)
    {
        e.Cancel = true;
        cancellation.Cancel();
    }
};

// One HttpClient for the whole run, so connections are reused. ApiClient applies its own timeouts.
using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
http.DefaultRequestHeaders.UserAgent.ParseAdd("currency-weather-tool/1.0");

return await new ToolApp(http, Console.Out, Console.Error, TimeProvider.System)
    .RunAsync(args, cancellation.Token);
