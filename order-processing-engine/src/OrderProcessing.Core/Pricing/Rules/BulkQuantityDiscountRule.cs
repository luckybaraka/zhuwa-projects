using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Pricing.Rules;

/// <summary>Percentage off any single line bought in large enough quantity.</summary>
public sealed class BulkQuantityDiscountRule : IPricingRule
{
    public BulkQuantityDiscountRule(int minimumQuantity, decimal percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumQuantity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100m);
        MinimumQuantity = minimumQuantity;
        Percent = percent;
    }

    public int MinimumQuantity { get; }

    public decimal Percent { get; }

    public string Name => "Bulk discount";

    public PricingStage Stage => PricingStage.LineDiscount;

    public void Apply(PriceCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);

        var lines = calculation.Order.Lines;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.Quantity >= MinimumQuantity)
            {
                calculation.DiscountLine(
                    index,
                    Money.PercentOf(calculation.LineNet(index), Percent),
                    Name,
                    $"{Percent}% off {line.Quantity} x {line.Sku} ({MinimumQuantity}+ units)");
            }
        }
    }
}
