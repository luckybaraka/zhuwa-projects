namespace OrderProcessing.Core.Input;

/// <summary>Everything read from one input file.</summary>
/// <param name="SourceName">File name, shown in the report.</param>
/// <param name="Records">Records that were readable and go on to validation.</param>
/// <param name="Unreadable">Records that could not be read as an order object at all.</param>
public sealed record OrderBatch(string SourceName, IReadOnlyList<OrderRecord> Records, IReadOnlyList<RejectedOrder> Unreadable)
{
    public int TotalRecords => Records.Count + Unreadable.Count;
}
