using OrderProcessing.Core.Input;

namespace OrderProcessing.Core.Validation;

/// <summary>The result of validating a batch: every record ends up in exactly one list.</summary>
public sealed record ValidationOutcome(IReadOnlyList<ValidatedOrder> Accepted, IReadOnlyList<RejectedOrder> Rejected);
