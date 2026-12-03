using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Pricing.Rules;

/// <summary>Loyalty discount: a percentage off the order, depending on the customer's tier.</summary>
public sealed class CustomerTierDiscountRule : IPricingRule
{
    private readonly Dictionary<CustomerTier, decimal> _percentByTier;

    /// <param name="percentByTier">Discount percent per tier; tiers not listed get nothing.</param>
    public CustomerTierDiscountRule(IReadOnlyDictionary<CustomerTier, decimal> percentByTier)
    {
        ArgumentNullException.ThrowIfNull(percentByTier);
        foreach (var percent in percentByTier.Values)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(percent);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100m);
        }

        _percentByTier = new Dictionary<CustomerTier, decimal>(percentByTier);
    }

    public string Name => "Tier discount";

    public PricingStage Stage => PricingStage.OrderDiscount;

    public decimal PercentFor(CustomerTier tier) => _percentByTier.GetValueOrDefault(tier);

    public void Apply(PriceCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);

        var tier = calculation.Order.Customer.Tier;
        var percent = PercentFor(tier);
        if (percent > 0)
        {
            calculation.DiscountOrder(
                Money.PercentOf(calculation.Subtotal, percent),
                Name,
                $"{percent}% {tier} customer discount");
        }
    }
}
