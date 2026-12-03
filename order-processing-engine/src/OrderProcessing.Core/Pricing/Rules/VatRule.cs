using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Pricing.Rules;

/// <summary>
/// Value-added tax on the discounted goods plus shipping (prices in the input exclude VAT).
/// It runs last, so it is charged on what the customer actually pays for.
/// </summary>
public sealed class VatRule : IPricingRule
{
    public VatRule(decimal ratePercent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ratePercent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ratePercent, 100m);
        RatePercent = ratePercent;
    }

    public decimal RatePercent { get; }

    public string Name => "VAT";

    public PricingStage Stage => PricingStage.Tax;

    public void Apply(PriceCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);

        var taxable = calculation.Subtotal + calculation.Shipping;
        calculation.AddTax(Money.PercentOf(taxable, RatePercent), Name, $"VAT at {RatePercent}% on {Money.Format(taxable)}");
    }
}
