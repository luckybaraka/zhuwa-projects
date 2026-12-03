using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Pricing;
using OrderProcessing.Core.Pricing.Rules;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Pricing;

/// <summary>Each rule tested on its own, in an engine with only that rule.</summary>
public class PricingRuleTests
{
    private static PricedOrder PriceWith(Order order, params IPricingRule[] rules) => new PricingEngine(rules).Price(order);

    // ---- Bulk quantity ----

    [Fact]
    public void Bulk_LineAtThreshold_GetsDiscount()
    {
        var priced = PriceWith(Order(lines: [Line("A", 10, 100m)]), new BulkQuantityDiscountRule(10, 10m));

        Assert.Equal(100m, priced.Lines[0].Discount);
        Assert.Equal(900m, priced.Lines[0].Net);
        var adjustment = Assert.Single(priced.Adjustments);
        Assert.Equal("A", adjustment.Sku);
        Assert.Equal(PricingStage.LineDiscount, adjustment.Stage);
    }

    [Fact]
    public void Bulk_LineBelowThreshold_GetsNothing()
    {
        var priced = PriceWith(Order(lines: [Line("A", 9, 100m)]), new BulkQuantityDiscountRule(10, 10m));

        Assert.Equal(0m, priced.TotalDiscount);
        Assert.Empty(priced.Adjustments);
    }

    [Fact]
    public void Bulk_IsWorkedOutPerLine_NotOnTheOrderTotal()
    {
        // 6 + 6 units of different products is 12 units, but neither line reaches 10.
        var order = Order(lines: [Line("A", 6, 100m), Line("B", 6, 100m), Line("C", 12, 50m)]);

        var priced = PriceWith(order, new BulkQuantityDiscountRule(10, 10m));

        Assert.Equal([0m, 0m, 60m], priced.Lines.Select(l => l.Discount));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(10, 101)]
    public void Bulk_InvalidSettings_Throw(int minimum, decimal percent) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BulkQuantityDiscountRule(minimum, percent));

    // ---- Customer tier ----

    private static CustomerTierDiscountRule TierRule() => new(new Dictionary<CustomerTier, decimal>
    {
        [CustomerTier.Silver] = 5m,
        [CustomerTier.Gold] = 10m,
    });

    [Theory]
    [InlineData(CustomerTier.Standard, 0)]
    [InlineData(CustomerTier.Silver, 50)]
    [InlineData(CustomerTier.Gold, 100)]
    public void Tier_DiscountDependsOnTier(CustomerTier tier, decimal expectedDiscount)
    {
        var priced = PriceWith(Order(customer: Customer(tier: tier), lines: [Line(unitPrice: 1000m)]), TierRule());

        Assert.Equal(expectedDiscount, priced.OrderDiscounts);
    }

    [Fact]
    public void Tier_AppliesAfterLineDiscounts()
    {
        var order = Order(customer: Customer(tier: CustomerTier.Gold), lines: [Line("A", 10, 100m)]);

        var priced = PriceWith(order, TierRule(), new BulkQuantityDiscountRule(10, 10m));

        // 1,000 → bulk 10% → 900 → gold 10% → 810.
        Assert.Equal(90m, priced.OrderDiscounts);
        Assert.Equal(810m, priced.NetSubtotal);
    }

    [Fact]
    public void Tier_PercentFor_UnlistedTierIsZero() =>
        Assert.Equal(0m, TierRule().PercentFor(CustomerTier.Standard));

    [Fact]
    public void Tier_InvalidPercent_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CustomerTierDiscountRule(new Dictionary<CustomerTier, decimal> { [CustomerTier.Gold] = -1m }));

    // ---- Promo codes ----

    private static PromoCodeRule PromoRule() => new(PricingPolicy.Promotions);

    [Fact]
    public void Promo_NoCode_DoesNothing()
    {
        var priced = PriceWith(Order(), PromoRule());

        Assert.Empty(priced.Adjustments);
        Assert.Empty(priced.Notes);
    }

    [Fact]
    public void Promo_PercentOff()
    {
        var priced = PriceWith(Order(promo: "save10", lines: [Line(unitPrice: 2000m)]), PromoRule());

        Assert.Equal(200m, priced.OrderDiscounts);
        Assert.Equal(PromoCodeRule.RuleName, Assert.Single(priced.Adjustments).Rule);
    }

    [Fact]
    public void Promo_AmountOff_WhenMinimumMet()
    {
        var priced = PriceWith(Order(promo: "FLAT500", lines: [Line(unitPrice: 5000m)]), PromoRule());

        Assert.Equal(500m, priced.OrderDiscounts);
    }

    [Fact]
    public void Promo_AmountOff_BelowMinimum_IsIgnoredWithNote()
    {
        var priced = PriceWith(Order(promo: "FLAT500", lines: [Line(unitPrice: 4999.99m)]), PromoRule());

        Assert.Equal(0m, priced.OrderDiscounts);
        Assert.Equal(IssueCodes.PromoNotEligible, Assert.Single(priced.Notes).Code);
    }

    [Fact]
    public void Promo_AmountOff_NeverTakesTheOrderBelowZero()
    {
        var rule = new PromoCodeRule([new Promotion("BIG", PromotionKind.AmountOff, 1000m)]);

        var priced = PriceWith(Order(promo: "BIG", lines: [Line(unitPrice: 300m)]), rule);

        Assert.Equal(300m, priced.OrderDiscounts);
        Assert.Equal(0m, priced.NetSubtotal);
    }

    [Fact]
    public void Promo_FreeShipping_WaivesShippingFee()
    {
        var order = Order(promo: "FREESHIP", lines: [Line(unitPrice: 100m)]);

        var priced = PriceWith(order, PromoRule(), new ShippingRule(350m, 10_000m));

        Assert.Equal(0m, priced.Shipping);
        Assert.Equal(0m, priced.TotalDiscount);
    }

    [Fact]
    public void Promo_UnknownCode_IsIgnoredWithNote()
    {
        var priced = PriceWith(Order(promo: "NOPE"), PromoRule());

        Assert.Equal(0m, priced.TotalDiscount);
        var note = Assert.Single(priced.Notes);
        Assert.Equal(IssueCodes.PromoUnknown, note.Code);
        Assert.Contains("NOPE", note.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Promo_DuplicateCodes_Throw() =>
        Assert.Throws<ArgumentException>(() => new PromoCodeRule(
            [new Promotion("A", PromotionKind.FreeShipping), new Promotion("a", PromotionKind.FreeShipping)]));

    [Fact]
    public void Promotion_NormalisesCode() =>
        Assert.Equal("SPRING", new Promotion(" spring ", PromotionKind.PercentOff, 5m).Code);

    [Theory]
    [InlineData(PromotionKind.PercentOff, 101, 0)]
    [InlineData(PromotionKind.AmountOff, -1, 0)]
    [InlineData(PromotionKind.AmountOff, 10, -1)]
    public void Promotion_InvalidValues_Throw(PromotionKind kind, decimal value, decimal minimum) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Promotion("X", kind, value, minimum));

    // ---- Shipping ----

    [Fact]
    public void Shipping_BelowThreshold_ChargesFlatFee()
    {
        var priced = PriceWith(Order(lines: [Line(unitPrice: 9999.99m)]), new ShippingRule(350m, 10_000m));

        Assert.Equal(350m, priced.Shipping);
        Assert.Equal(PricingStage.Shipping, Assert.Single(priced.Adjustments).Stage);
    }

    [Fact]
    public void Shipping_AtThreshold_IsFree() =>
        Assert.Equal(0m, PriceWith(Order(lines: [Line(unitPrice: 10_000m)]), new ShippingRule(350m, 10_000m)).Shipping);

    [Fact]
    public void Shipping_UsesTheDiscountedSubtotal()
    {
        // 10,500 gross is over the threshold, but after the gold discount it is 9,450.
        var order = Order(customer: Customer(tier: CustomerTier.Gold), lines: [Line(unitPrice: 10_500m)]);

        var priced = PriceWith(order, TierRule(), new ShippingRule(350m, 10_000m));

        Assert.Equal(350m, priced.Shipping);
    }

    [Fact]
    public void Shipping_ZeroFee_RecordsNothing() =>
        Assert.Empty(PriceWith(Order(), new ShippingRule(0m, 10_000m)).Adjustments);

    // ---- VAT ----

    [Fact]
    public void Vat_IsChargedOnDiscountedGoodsPlusShipping()
    {
        var order = Order(customer: Customer(tier: CustomerTier.Gold), lines: [Line(unitPrice: 1000m)]);

        var priced = PriceWith(order, new VatRule(16m), new ShippingRule(350m, 10_000m), TierRule());

        // (900 + 350) × 16% = 200.
        Assert.Equal(200m, priced.Tax);
        Assert.Equal(1450m, priced.Total);
    }

    [Fact]
    public void Vat_IsRoundedToCents() =>
        Assert.Equal(0.53m, PriceWith(Order(lines: [Line(unitPrice: 3.33m)]), new VatRule(16m)).Tax);

    [Fact]
    public void Vat_ZeroRate_ChargesNothing() =>
        Assert.Equal(0m, PriceWith(Order(), new VatRule(0m)).Tax);

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Vat_InvalidRate_Throws(decimal rate) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new VatRule(rate));

    [Fact]
    public void Shipping_NegativeSettings_Throw() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShippingRule(-1m, 0m));
}
