using OrderProcessing.Core.Input;
using OrderProcessing.Core.Pricing;

namespace OrderProcessing.Core.Processing;

/// <summary>
/// Everything that came out of processing one input: priced orders, rejected records and
/// warnings. Every input record is either in <see cref="Orders"/> or in <see cref="Rejected"/>.
/// </summary>
public sealed record ProcessingResult(
    string SourceName,
    int RecordsRead,
    IReadOnlyList<PricedOrder> Orders,
    IReadOnlyList<RejectedOrder> Rejected,
    IReadOnlyList<OrderWarning> Warnings);
