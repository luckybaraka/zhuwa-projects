using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Validation;

/// <summary>An order that passed validation, plus any warnings about defaults applied.</summary>
/// <param name="Position">1-based position of the record in the input file.</param>
/// <param name="Order">The clean order.</param>
/// <param name="Warnings">Problems that were fixed with a safe default (may be empty).</param>
public sealed record ValidatedOrder(int Position, Order Order, IReadOnlyList<Issue> Warnings);
