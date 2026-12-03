using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Pricing;

/// <summary>
/// The running state of one order's price while the rules work on it. Rules can only change
/// it through the methods below, and these enforce the money rules in one place:
/// amounts are rounded to cents, a discount can never take a line or the order below
/// zero, and each kind of change is allowed only in its own <see cref="PricingStage"/>.
/// </summary>
public sealed class PriceCalculation
{
    private readonly decimal[] _lineDiscounts;
    private readonly List<Adjustment> _adjustments = [];
    private readonly List<Issue> _notes = [];

    internal PriceCalculation(Order order)
    {
        Order = order;
        _lineDiscounts = new decimal[order.Lines.Count];
        GrossSubtotal = order.Lines.Sum(line => line.Gross);
    }

    public Order Order { get; }

    /// <summary>The stage the engine is running; set by the engine before each rule.</summary>
    internal PricingStage Stage { get; set; }

    public decimal GrossSubtotal { get; }

    public decimal OrderDiscountTotal { get; private set; }

    /// <summary>Goods value after every discount applied so far (excludes shipping and VAT).</summary>
    public decimal Subtotal => GrossSubtotal - _lineDiscounts.Sum() - OrderDiscountTotal;

    public decimal Shipping { get; private set; }

    public decimal Tax { get; private set; }

    /// <summary>Why shipping is free, if a rule waived it; null otherwise.</summary>
    public string? ShippingWaivedBecause { get; private set; }

    /// <summary>A line's value after its line discounts so far.</summary>
    public decimal LineNet(int index) => Order.Lines[index].Gross - _lineDiscounts[index];

    /// <summary>Takes up to <paramref name="amount"/> off one line (never below zero).</summary>
    public void DiscountLine(int index, decimal amount, string rule, string description)
    {
        Require(PricingStage.LineDiscount);
        var applied = Money.Round(Math.Min(amount, LineNet(index)));
        if (applied <= 0)
        {
            return;
        }

        _lineDiscounts[index] += applied;
        _adjustments.Add(new Adjustment(Stage, rule, description, applied, Order.Lines[index].Sku));
    }

    /// <summary>Takes up to <paramref name="amount"/> off the whole order (never below zero).</summary>
    public void DiscountOrder(decimal amount, string rule, string description)
    {
        Require(PricingStage.OrderDiscount);
        var applied = Money.Round(Math.Min(amount, Subtotal));
        if (applied <= 0)
        {
            return;
        }

        OrderDiscountTotal += applied;
        _adjustments.Add(new Adjustment(Stage, rule, description, applied));
    }

    /// <summary>Marks shipping as free; the shipping rule then charges nothing.</summary>
    public void WaiveShipping(string reason)
    {
        Require(PricingStage.OrderDiscount);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ShippingWaivedBecause = reason;
    }

    public void ChargeShipping(decimal amount, string rule, string description)
    {
        Require(PricingStage.Shipping);
        var charged = Money.Round(amount);
        if (charged <= 0)
        {
            return;
        }

        Shipping += charged;
        _adjustments.Add(new Adjustment(Stage, rule, description, charged));
    }

    public void AddTax(decimal amount, string rule, string description)
    {
        Require(PricingStage.Tax);
        var charged = Money.Round(amount);
        if (charged <= 0)
        {
            return;
        }

        Tax += charged;
        _adjustments.Add(new Adjustment(Stage, rule, description, charged));
    }

    /// <summary>Records a warning about pricing (the order is still priced).</summary>
    public void AddNote(Issue note)
    {
        ArgumentNullException.ThrowIfNull(note);
        _notes.Add(note);
    }

    internal PricedOrder ToPricedOrder() => new(
        Order,
        [.. Order.Lines.Select((line, index) => new PricedLine(line, _lineDiscounts[index]))],
        OrderDiscountTotal,
        Shipping,
        Tax,
        _adjustments,
        _notes);

    private void Require(PricingStage allowed)
    {
        if (Stage != allowed)
        {
            throw new InvalidOperationException(
                $"This change belongs to the {allowed} stage, but the {Stage} stage is running. Check the rule's Stage.");
        }
    }
}
