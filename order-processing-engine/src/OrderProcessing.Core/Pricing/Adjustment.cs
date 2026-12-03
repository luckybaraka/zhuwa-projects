namespace OrderProcessing.Core.Pricing;

/// <summary>
/// One change a rule made to an order's price. Kept so every total can be explained
/// line by line ("why did this customer pay this much?").
/// </summary>
/// <param name="Stage">Which stage made the change; tells discounts from charges.</param>
/// <param name="Rule">Name of the rule that made it.</param>
/// <param name="Description">What happened, in plain words.</param>
/// <param name="Amount">Always positive: a discount taken off, or a charge added.</param>
/// <param name="Sku">The product line it applies to, or null for the whole order.</param>
public sealed record Adjustment(PricingStage Stage, string Rule, string Description, decimal Amount, string? Sku = null)
{
    public bool IsDiscount => Stage is PricingStage.LineDiscount or PricingStage.OrderDiscount;
}
