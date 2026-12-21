namespace CalculatorAndConverter.App;

// Where the live GHS to USD rate comes from. The console app depends on this interface instead of
// on the HTTP class, so its tests can supply a rate, or a failure, without using the network.
public interface IExchangeRateSource
{
    /// <exception cref="ExchangeRateUnavailableException">No usable rate could be fetched.</exception>
    Task<decimal> GetUsdPerGhsAsync(CancellationToken cancellationToken);
}

// The one failure a rate source reports. The message is written for the user.
public sealed class ExchangeRateUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
