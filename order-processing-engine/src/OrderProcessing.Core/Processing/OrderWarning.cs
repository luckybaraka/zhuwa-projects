using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Processing;

/// <summary>A warning about an order that was still processed (a default was applied).</summary>
/// <param name="Position">1-based position of the order in the input file.</param>
/// <param name="OrderId">The order the warning is about.</param>
/// <param name="Issue">What was wrong and what was done about it.</param>
public sealed record OrderWarning(int Position, string OrderId, Issue Issue);
