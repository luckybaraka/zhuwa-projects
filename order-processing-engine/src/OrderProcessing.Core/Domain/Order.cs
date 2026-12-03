using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Domain;

/// <summary>
/// A valid order. Only clean data gets this far: the validator turns raw JSON into orders,
/// and the constructor checks again the invariants the rest of the engine relies on.
/// </summary>
public sealed record Order
{
    public Order(string id, DateTimeOffset placedAt, Customer customer, IReadOnlyList<OrderLine> lines, string? promoCode = null)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            throw new ArgumentException("An order needs at least one line.", nameof(lines));
        }

        Id = Guard.NotBlank(id, nameof(id));
        PlacedAt = placedAt;
        Customer = customer;
        Lines = [.. lines];
        PromoCode = string.IsNullOrWhiteSpace(promoCode) ? null : promoCode.Trim().ToUpperInvariant();
    }

    public string Id { get; }

    /// <summary>When the order was placed, with the offset it was recorded in.</summary>
    public DateTimeOffset PlacedAt { get; }

    /// <summary>
    /// The calendar day the order counts towards: the date in the order's own time zone,
    /// so an order placed at 23:30 in Nairobi counts for that day, not the next UTC day.
    /// </summary>
    public DateOnly Day => DateOnly.FromDateTime(PlacedAt.DateTime);

    public Customer Customer { get; }

    public IReadOnlyList<OrderLine> Lines { get; }

    /// <summary>Upper-cased promotion code, or null when none was given.</summary>
    public string? PromoCode { get; }

    public int Units => Lines.Sum(line => line.Quantity);
}
