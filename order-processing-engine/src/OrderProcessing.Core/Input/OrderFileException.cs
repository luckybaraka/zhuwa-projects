namespace OrderProcessing.Core.Input;

/// <summary>
/// The input file as a whole cannot be used: it is missing, unreadable, not JSON, or not
/// shaped like a list of orders. Nothing can be processed, so this is an exception.
/// A single bad order inside a good file is not; it becomes a <see cref="RejectedOrder"/>.
/// The original exception is kept as <see cref="Exception.InnerException"/>.
/// </summary>
public sealed class OrderFileException : Exception
{
    public OrderFileException()
    {
    }

    public OrderFileException(string message)
        : base(message)
    {
    }

    public OrderFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
