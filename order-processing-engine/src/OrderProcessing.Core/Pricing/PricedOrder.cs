using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Pricing;

/// <summary>A product line with its line-level discount applied.</summary>
public sealed record PricedLine(OrderLine Line, decimal Discount)
{
    public decimal Gross => Line.Gross;

    public decimal Net => Gross - Discount;
}

/// <summary>
/// The finished price of one order. Immutable: built once by the <see cref="PricingEngine"/>.
/// All amounts are rounded to cents, and <see cref="Total"/> is exactly
/// gross − discounts + shipping + tax.
/// </summary>
public sealed record PricedOrder
{
    public PricedOrder(
        Order order,
        IReadOnlyList<PricedLine> lines,
        decimal orderDiscounts,
        decimal shipping,
        decimal tax,
        IReadOnlyList<Adjustment> adjustments,
        IReadOnlyList<Issue> notes)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(adjustments);
        ArgumentNullException.ThrowIfNull(notes);

        Order = order;
        Lines = [.. lines];
        OrderDiscounts = orderDiscounts;
        Shipping = shipping;
        Tax = tax;
        Adjustments = [.. adjustments];
        Notes = [.. notes];
    }

    public Order Order { get; }

    public IReadOnlyList<PricedLine> Lines { get; }

    /// <summary>Sum of quantity × unit price, before anything else.</summary>
    public decimal GrossSubtotal => Lines.Sum(line => line.Gross);

    public decimal LineDiscounts => Lines.Sum(line => line.Discount);

    public decimal OrderDiscounts { get; }

    public decimal TotalDiscount => LineDiscounts + OrderDiscounts;

    /// <summary>Value of the goods after all discounts, excluding shipping and VAT ("net sales").</summary>
    public decimal NetSubtotal => GrossSubtotal - TotalDiscount;

    public decimal Shipping { get; }

    public decimal Tax { get; }

    /// <summary>What the customer pays.</summary>
    public decimal Total => NetSubtotal + Shipping + Tax;

    public IReadOnlyList<Adjustment> Adjustments { get; }

    /// <summary>Pricing warnings, e.g. an unknown promo code that was ignored.</summary>
    public IReadOnlyList<Issue> Notes { get; }
}
