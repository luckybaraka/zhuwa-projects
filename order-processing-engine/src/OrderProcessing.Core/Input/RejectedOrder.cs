using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Input;

/// <summary>
/// A record that was left out of every total, with all the reasons why. Reasons are
/// collected together so whoever fixes the data sees every problem in one pass.
/// </summary>
/// <param name="Position">1-based position of the record in the input file.</param>
/// <param name="OrderId">The order id if one could be read, otherwise null.</param>
/// <param name="Issues">Every reason the record was rejected (never empty).</param>
public sealed record RejectedOrder(int Position, string? OrderId, IReadOnlyList<Issue> Issues)
{
    /// <summary>"ORD-1001" or "record #7" when the id is unknown.</summary>
    public string Label => OrderId ?? $"record #{Position}";
}
