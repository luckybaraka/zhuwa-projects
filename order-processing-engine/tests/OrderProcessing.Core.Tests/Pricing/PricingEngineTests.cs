using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Pricing;
using OrderProcessing.Core.Pricing.Rules;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Pricing;

public class PricingEngineTests
{
    [Fact]
    public void Rules_RunStageByStage_WhateverOrderTheyWereGivenIn()
    {
        var engine = new PricingEngine(
        [
            new VatRule(16m),
            new ShippingRule(350m, 10_000m),
            new PromoCodeRule([]),
            new BulkQuantityDiscountRule(10, 10m),
        ]);

        Assert.Equal(
            [PricingStage.LineDiscount, PricingStage.OrderDiscount, PricingStage.Shipping, PricingStage.Tax],
            engine.Rules.Select(r => r.Stage));
    }

    [Fact]
    public void Rules_InTheSameStage_KeepTheirOrder()
    {
        var first = new RecordingRule("first", PricingStage.OrderDiscount);
        var second = new RecordingRule("second", PricingStage.OrderDiscount);

        var engine = new PricingEngine([second, new VatRule(16m), first]);

        Assert.Equal(["second", "first", "VAT"], engine.Rules.Select(r => r.Name));
    }

    [Fact]
    public void NoRules_PriceIsGross()
    {
        var priced = new PricingEngine([]).Price(Order(lines: [Line("A", 2, 150m)]));

        Assert.Equal(300m, priced.GrossSubtotal);
        Assert.Equal(300m, priced.Total);
    }

    [Fact]
    public void RuleChangingSomethingOutsideItsStage_Throws()
    {
        var engine = new PricingEngine([new MisbehavingRule()]);

        var ex = Assert.Throws<InvalidOperationException>(() => engine.Price(Order()));

        Assert.Contains("OrderDiscount stage", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LineDiscount_NeverTakesALineBelowZero()
    {
        var engine = new PricingEngine([new FixedLineDiscount(500m)]);

        var priced = engine.Price(Order(lines: [Line(unitPrice: 200m)]));

        Assert.Equal(200m, priced.Lines[0].Discount);
        Assert.Equal(0m, priced.Total);
    }

    /// <summary>
    /// Worked example from the README: Gold customer, SAVE10, 10 keyboards at 4,500.
    /// 45,000 → bulk 10% → 40,500 → gold 10% → 36,450 → SAVE10 10% → 32,805;
    /// shipping free (≥ 10,000); VAT 16% = 5,248.80; total 38,053.80.
    /// </summary>
    [Fact]
    public void DefaultRules_WorkedExample()
    {
        var order = Order(
            customer: Customer(tier: CustomerTier.Gold),
            promo: "SAVE10",
            lines: [Line("KB-100", 10, 4500m)]);

        var priced = Priced(order);

        Assert.Equal(45_000m, priced.GrossSubtotal);
        Assert.Equal(4_500m, priced.LineDiscounts);
        Assert.Equal(7_695m, priced.OrderDiscounts);
        Assert.Equal(32_805m, priced.NetSubtotal);
        Assert.Equal(0m, priced.Shipping);
        Assert.Equal(5_248.80m, priced.Tax);
        Assert.Equal(38_053.80m, priced.Total);
        Assert.Equal(
            ["Bulk discount", "Tier discount", "Promo code", "VAT"],
            priced.Adjustments.Select(a => a.Rule));
    }

    [Fact]
    public void DefaultRules_SmallStandardOrder_PaysShippingAndVat()
    {
        var priced = Priced(Order(lines: [Line(unitPrice: 1800m)]));

        Assert.Equal(350m, priced.Shipping);
        Assert.Equal(344m, priced.Tax);
        Assert.Equal(2494m, priced.Total);
    }

    [Fact]
    public void Total_IsAlwaysTheSumOfItsParts()
    {
        var order = Order(
            customer: Customer(tier: CustomerTier.Silver),
            promo: "SAVE10",
            lines: [Line("A", 3, 33.33m), Line("B", 11, 7.77m)]);

        var priced = Priced(order);

        Assert.Equal(priced.GrossSubtotal - priced.TotalDiscount + priced.Shipping + priced.Tax, priced.Total);
        Assert.Equal(priced.Adjustments.Where(a => a.IsDiscount).Sum(a => a.Amount), priced.TotalDiscount);
        Assert.All(priced.Adjustments, a => Assert.Equal(Math.Round(a.Amount, 2), a.Amount));
    }

    [Fact]
    public void Price_NullOrder_Throws() =>
        Assert.Throws<ArgumentNullException>(() => PricingEngine.CreateDefault().Price(null!));

    [Fact]
    public void DefaultPolicy_HasFiveRules() =>
        Assert.Equal(5, PricingEngine.CreateDefault().Rules.Count);

    private sealed class RecordingRule(string name, PricingStage stage) : IPricingRule
    {
        public string Name => name;

        public PricingStage Stage => stage;

        public void Apply(PriceCalculation calculation)
        {
        }
    }

    /// <summary>Claims to be a line rule but tries to make an order-level discount.</summary>
    private sealed class MisbehavingRule : IPricingRule
    {
        public string Name => "Bad";

        public PricingStage Stage => PricingStage.LineDiscount;

        public void Apply(PriceCalculation calculation) => calculation.DiscountOrder(1m, Name, "oops");
    }

    private sealed class FixedLineDiscount(decimal amount) : IPricingRule
    {
        public string Name => "Fixed";

        public PricingStage Stage => PricingStage.LineDiscount;

        public void Apply(PriceCalculation calculation) => calculation.DiscountLine(0, amount, Name, "fixed");
    }
}
