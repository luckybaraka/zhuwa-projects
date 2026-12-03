using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Pricing.Rules;

namespace OrderProcessing.Core.Pricing;

/// <summary>
/// The shop's standard pricing rules, all in one place so they are easy to find and change.
/// Amounts are in KES and prices in the input exclude VAT.
/// </summary>
public static class PricingPolicy
{
    /// <summary>A line with at least this many units gets the bulk discount.</summary>
    public const int BulkMinimumQuantity = 10;

    public const decimal BulkDiscountPercent = 10m;

    public const decimal SilverDiscountPercent = 5m;

    public const decimal GoldDiscountPercent = 10m;

    public const decimal ShippingFee = 350.00m;

    /// <summary>Shipping is free when the discounted subtotal is at least this much.</summary>
    public const decimal FreeShippingFrom = 10_000m;

    /// <summary>Kenyan standard VAT rate.</summary>
    public const decimal VatPercent = 16m;

    public static IReadOnlyList<Promotion> Promotions { get; } =
    [
        new("SAVE10", PromotionKind.PercentOff, 10m),
        new("FLAT500", PromotionKind.AmountOff, 500m, minimumSubtotal: 5_000m),
        new("FREESHIP", PromotionKind.FreeShipping),
    ];

    /// <summary>
    /// The standard rules. Registration order matters only inside a stage: the tier
    /// discount comes before the promo code, so a percentage promo applies to the
    /// already-discounted subtotal (discounts compound rather than add up).
    /// </summary>
    public static IReadOnlyList<IPricingRule> DefaultRules() =>
    [
        new BulkQuantityDiscountRule(BulkMinimumQuantity, BulkDiscountPercent),
        new CustomerTierDiscountRule(new Dictionary<CustomerTier, decimal>
        {
            [CustomerTier.Silver] = SilverDiscountPercent,
            [CustomerTier.Gold] = GoldDiscountPercent,
        }),
        new PromoCodeRule(Promotions),
        new ShippingRule(ShippingFee, FreeShippingFrom),
        new VatRule(VatPercent),
    ];
}
