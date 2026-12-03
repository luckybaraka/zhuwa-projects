namespace OrderProcessing.Core.Input;

// Raw shapes of the input JSON. Every property is nullable on purpose: the file is
// untrusted, so the reader accepts whatever is there and the validator decides what is
// missing or wrong. Domain types never see these classes.

/// <summary>One order exactly as it appears in the input file.</summary>
public sealed class OrderDto
{
    public string? OrderId { get; init; }

    /// <summary>ISO 8601 date or date-time, e.g. "2026-11-24T14:05:00+03:00" or "2026-11-24".</summary>
    public string? OrderDate { get; init; }

    /// <summary>Optional. Only KES is accepted; missing means KES.</summary>
    public string? Currency { get; init; }

    public CustomerDto? Customer { get; init; }

    public string? PromoCode { get; init; }

    public IReadOnlyList<OrderLineDto?>? Items { get; init; }
}

/// <summary>The customer block of an order.</summary>
public sealed class CustomerDto
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    /// <summary>"Standard", "Silver" or "Gold" (any case). Missing means Standard.</summary>
    public string? Tier { get; init; }
}

/// <summary>One item line of an order.</summary>
public sealed class OrderLineDto
{
    public string? Sku { get; init; }

    public string? Name { get; init; }

    /// <summary>Read as decimal so "2.5" gives a clear "must be a whole number" error.</summary>
    public decimal? Quantity { get; init; }

    public decimal? UnitPrice { get; init; }
}
