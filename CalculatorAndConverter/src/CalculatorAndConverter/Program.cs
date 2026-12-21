using CalculatorAndConverter.App;

// The only place that touches the real console and network. Everything below is handed what it
// needs, which is what makes it testable.
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

await new ConsoleApp(Console.In, Console.Out, new LiveFxRateService(http)).RunAsync();
