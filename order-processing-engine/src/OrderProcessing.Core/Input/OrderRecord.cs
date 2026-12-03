namespace OrderProcessing.Core.Input;

/// <summary>An order read from the file, still unvalidated.</summary>
/// <param name="Position">1-based position of the record in the input, used in messages.</param>
/// <param name="Order">The raw order data.</param>
public sealed record OrderRecord(int Position, OrderDto Order);
