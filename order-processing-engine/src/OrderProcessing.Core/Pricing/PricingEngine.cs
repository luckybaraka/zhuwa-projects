using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Pricing;

/// <summary>
/// Prices orders by running a set of <see cref="IPricingRule"/>s stage by stage.
/// Within a stage, rules run in the order they were given (the sort is stable).
/// </summary>
public sealed class PricingEngine
{
    public PricingEngine(IEnumerable<IPricingRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Rules = [.. rules.OrderBy(rule => rule.Stage)];
    }

    /// <summary>The rules in the order they run.</summary>
    public IReadOnlyList<IPricingRule> Rules { get; }

    /// <summary>An engine with the shop's standard rules (see <see cref="PricingPolicy"/>).</summary>
    public static PricingEngine CreateDefault() => new(PricingPolicy.DefaultRules());

    public PricedOrder Price(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var calculation = new PriceCalculation(order);
        foreach (var rule in Rules)
        {
            calculation.Stage = rule.Stage;
            rule.Apply(calculation);
        }

        return calculation.ToPricedOrder();
    }
}
