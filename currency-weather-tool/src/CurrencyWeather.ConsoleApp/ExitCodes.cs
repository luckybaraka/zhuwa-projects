namespace CurrencyWeather.ConsoleApp;

/// <summary>Lets scripts tell the outcomes apart.</summary>
internal static class ExitCodes
{
    public const int Success = 0;
    public const int UsageError = 2;
    public const int ServiceFailure = 3;
    public const int NotFound = 4;

    /// <summary>The usual code for a program stopped with Ctrl+C (128 + SIGINT).</summary>
    public const int Cancelled = 130;
}
