namespace OrderProcessing.Core.Pricing;

/// <summary>
/// The fixed order in which pricing happens. The engine runs rules stage by stage, so the
/// order of the calculation never depends on the order rules were registered in:
/// line discounts → order discounts → shipping → tax.
/// </summary>
public enum PricingStage
{
    /// <summary>Discounts on a single line (e.g. bulk quantity).</summary>
    LineDiscount = 0,

    /// <summary>Discounts on the whole order (e.g. loyalty tier, promo code).</summary>
    OrderDiscount = 1,

    /// <summary>Delivery charges, worked out on the discounted subtotal.</summary>
    Shipping = 2,

    /// <summary>Tax, worked out last on the discounted subtotal plus shipping.</summary>
    Tax = 3,
}
