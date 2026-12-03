namespace OrderProcessing.Core.Pricing;

/// <summary>What a promotion code gives.</summary>
public enum PromotionKind
{
    /// <summary><see cref="Promotion.Value"/> percent off the subtotal.</summary>
    PercentOff = 0,

    /// <summary>A fixed <see cref="Promotion.Value"/> in KES off the subtotal.</summary>
    AmountOff = 1,

    /// <summary>No shipping charge. <see cref="Promotion.Value"/> is not used.</summary>
    FreeShipping = 2,
}

/// <summary>A promotion code customers can enter.</summary>
public sealed record Promotion
{
    public Promotion(string code, PromotionKind kind, decimal value = 0, decimal minimumSubtotal = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfNegative(minimumSubtotal);
        if (kind == PromotionKind.PercentOff)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100m);
        }

        Code = code.Trim().ToUpperInvariant();
        Kind = kind;
        Value = value;
        MinimumSubtotal = minimumSubtotal;
    }

    /// <summary>Upper-case code, e.g. "SAVE10". Codes are matched ignoring case.</summary>
    public string Code { get; }

    public PromotionKind Kind { get; }

    public decimal Value { get; }

    /// <summary>The subtotal (after earlier discounts) needed for the code to apply.</summary>
    public decimal MinimumSubtotal { get; }
}
