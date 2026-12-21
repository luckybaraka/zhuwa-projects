using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.App;

// Fetches today's rate from open.er-api.com (free, no API key).
//
// The HttpClient is passed in instead of created here. That lets Program own one client for the
// whole run, and lets tests give it a fake handler that plays any response or failure.
public sealed class LiveFxRateService(HttpClient http) : IExchangeRateSource
{
    public static readonly Uri Endpoint = new("https://open.er-api.com/v6/latest/GHS");

    public async Task<decimal> GetUsdPerGhsAsync(CancellationToken cancellationToken)
    {
        string json;
        try
        {
            json = await http.GetStringAsync(Endpoint, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            string reason = ex.StatusCode is { } status
                ? $"the rate service answered with HTTP {(int)status}"
                : "could not connect to the rate service";
            throw new ExchangeRateUnavailableException(reason, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; the caller did not cancel.
            throw new ExchangeRateUnavailableException("the rate service did not respond in time", ex);
        }

        try
        {
            return ExchangeRateParser.ParseRate(json, "USD");
        }
        catch (FormatException ex)
        {
            throw new ExchangeRateUnavailableException("the rate service sent an unexpected response", ex);
        }
    }
}
