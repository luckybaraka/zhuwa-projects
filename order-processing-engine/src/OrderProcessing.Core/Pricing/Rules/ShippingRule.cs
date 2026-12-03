using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Pricing.Rules;

/// <summary>
/// Flat delivery fee, free once the discounted subtotal reaches a threshold (or when a
/// promotion has waived it).
/// </summary>
public sealed class ShippingRule : IPricingRule
{
    public ShippingRule(decimal flatFee, decimal freeFromSubtotal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(flatFee);
        ArgumentOutOfRangeException.ThrowIfNegative(freeFromSubtotal);
        FlatFee = flatFee;
        FreeFromSubtotal = freeFromSubtotal;
    }

    public decimal FlatFee { get; }

    public decimal FreeFromSubtotal { get; }

    public string Name => "Shipping";

    public PricingStage Stage => PricingStage.Shipping;

    public void Apply(PriceCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);

        if (calculation.ShippingWaivedBecause is not null || calculation.Subtotal >= FreeFromSubtotal)
        {
            return;
        }

        calculation.ChargeShipping(
            FlatFee, Name, $"Flat delivery fee (free from {Money.Format(FreeFromSubtotal)})");
    }
}
