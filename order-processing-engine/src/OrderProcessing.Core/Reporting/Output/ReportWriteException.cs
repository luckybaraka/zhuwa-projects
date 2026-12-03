namespace OrderProcessing.Core.Reporting.Output;

/// <summary>
/// The report could not be saved (bad path, no permission, disk full, ...).
/// The original exception is kept as <see cref="Exception.InnerException"/>.
/// </summary>
public sealed class ReportWriteException : Exception
{
    public ReportWriteException()
    {
    }

    public ReportWriteException(string message)
        : base(message)
    {
    }

    public ReportWriteException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
