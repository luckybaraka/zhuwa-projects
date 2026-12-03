namespace OrderProcessing.Core.Pricing;

/// <summary>
/// One pricing rule. New rules are added by writing a new class and registering it with
/// the <see cref="PricingEngine"/>. No existing code has to change (open/closed).
/// </summary>
public interface IPricingRule
{
    /// <summary>Short name shown next to every adjustment the rule makes.</summary>
    string Name { get; }

    /// <summary>When the rule runs. A rule may only make changes allowed in its stage.</summary>
    PricingStage Stage { get; }

    /// <summary>Inspects the order and records any adjustment on the calculation.</summary>
    void Apply(PriceCalculation calculation);
}
