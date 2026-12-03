using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Pricing;
using OrderProcessing.Core.Reporting;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Reporting;

/// <summary>
/// The LINQ queries are checked with an engine that has no rules, so every total equals the
/// gross amount and the expected numbers are easy to read.
/// </summary>
public class SalesQueriesTests
{
    private static readonly PricingEngine NoRules = new([]);

    private static PricedOrder P(string id, string customer, int day, params OrderLine[] lines) =>
        NoRules.Price(Order(id, Customer(customer), At(day), lines: lines));

    private static readonly IReadOnlyList<PricedOrder> Sample =
    [
        P("O1", "C-A", 23, Line("X", 1, 100m)),
        P("O2", "C-B", 23, Line("X", 2, 100m), Line("Y", 1, 50m)),
        P("O3", "C-A", 24, Line("Y", 4, 50m)),
        P("O4", "C-C", 26, Line("Z", 1, 1000m)),
    ];

    [Fact]
    public void TopCustomers_RankedByTotalSpent()
    {
        var top = SalesQueries.TopCustomers(Sample, 10);

        Assert.Equal(["C-C", "C-A", "C-B"], top.Select(c => c.CustomerId));
        Assert.Equal([1, 2, 3], top.Select(c => c.Rank));
        Assert.Equal([1000m, 300m, 250m], top.Select(c => c.TotalSpent));
    }

    [Fact]
    public void TopCustomers_AggregatesOrdersUnitsAndAverage()
    {
        var a = SalesQueries.TopCustomers(Sample, 10).Single(c => c.CustomerId == "C-A");

        Assert.Equal(2, a.Orders);
        Assert.Equal(5, a.Units);
        Assert.Equal(150m, a.AverageOrder);
    }

    [Fact]
    public void TopCustomers_TakesOnlyTheRequestedCount() =>
        Assert.Equal(["C-C"], SalesQueries.TopCustomers(Sample, 1).Select(c => c.CustomerId));

    [Fact]
    public void TopCustomers_TiesAreBrokenById()
    {
        var orders = new[] { P("O1", "C-Z", 23, Line()), P("O2", "C-M", 23, Line()) };

        Assert.Equal(["C-M", "C-Z"], SalesQueries.TopCustomers(orders, 5).Select(c => c.CustomerId));
    }

    [Fact]
    public void TopCustomers_SameIdInDifferentCase_IsOneCustomer()
    {
        var orders = new[] { P("O1", "c-a", 23, Line()), P("O2", "C-A", 24, Line()) };

        var customer = Assert.Single(SalesQueries.TopCustomers(orders, 5));
        Assert.Equal(2, customer.Orders);
    }

    [Fact]
    public void TopCustomers_ShowsNameAndTierFromTheLatestOrder()
    {
        var orders = new[]
        {
            NoRules.Price(Order("O1", Customer("C-1", CustomerTier.Silver, "Old Name"), At(25), lines: [Line()])),
            NoRules.Price(Order("O2", Customer("C-1", CustomerTier.Gold, "New Name"), At(26), lines: [Line()])),
            NoRules.Price(Order("O3", Customer("C-1", CustomerTier.Standard, "Older"), At(23), lines: [Line()])),
        };

        var customer = Assert.Single(SalesQueries.TopCustomers(orders, 5));
        Assert.Equal("New Name", customer.Name);
        Assert.Equal(CustomerTier.Gold, customer.Tier);
    }

    [Fact]
    public void SalesPerDay_OneRowPerDayOldestFirst()
    {
        var days = SalesQueries.SalesPerDay(Sample.Reverse());

        Assert.Equal(
            [new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 26)],
            days.Select(d => d.Date));
        Assert.Equal(new DailySales(new DateOnly(2026, 11, 23), 2, 4, 350m, 350m), days[0]);
    }

    [Fact]
    public void SalesPerDay_UsesTheOrdersLocalDate()
    {
        // 23:30 in Nairobi on the 29th is still the 29th, even though the next order is
        // only an hour later.
        var late = NoRules.Price(Order("O1", placedAt: new DateTimeOffset(2026, 11, 29, 23, 30, 0, Nairobi)));
        var next = NoRules.Price(Order("O2", placedAt: new DateTimeOffset(2026, 11, 30, 0, 30, 0, Nairobi)));

        Assert.Equal(2, SalesQueries.SalesPerDay([late, next]).Count);
    }

    [Fact]
    public void SalesPerDay_RevenueIncludesShippingAndVat_NetSalesDoesNot()
    {
        var day = Assert.Single(SalesQueries.SalesPerDay([Priced(Order(lines: [Line(unitPrice: 1000m)]))]));

        Assert.Equal(1000m, day.NetSales);
        Assert.Equal(1566m, day.Revenue); // (1,000 + 350) × 1.16
    }

    [Fact]
    public void TopProducts_RankedByNetSales()
    {
        var products = SalesQueries.TopProducts(Sample, 10);

        // Z 1,000; X 100 + 200 = 300; Y 50 + 200 = 250.
        Assert.Equal(["Z", "X", "Y"], products.Select(p => p.Sku));
        Assert.Equal(new ProductSales("Y", "Product Y", 5, 2, 250m), products[2]);
    }

    [Fact]
    public void TopProducts_UseNetAfterLineDiscounts()
    {
        var bulk = new PricingEngine([new OrderProcessing.Core.Pricing.Rules.BulkQuantityDiscountRule(10, 10m)]);
        var order = bulk.Price(Order(lines: [Line("A", 10, 10m)]));

        Assert.Equal(90m, Assert.Single(SalesQueries.TopProducts([order], 5)).NetSales);
    }

    [Fact]
    public void TopProducts_CountsOrdersNotLines()
    {
        var order = NoRules.Price(Order(lines: [Line("A", 1, 10m), Line("A", 2, 10m)]));

        var product = Assert.Single(SalesQueries.TopProducts([order], 5));
        Assert.Equal(1, product.Orders);
        Assert.Equal(3, product.Units);
    }

    [Fact]
    public void SalesByTier_GroupsInTierOrder()
    {
        var orders = new[]
        {
            Priced(Order("O1", Customer("C-1", CustomerTier.Gold), lines: [Line(unitPrice: 1000m)])),
            Priced(Order("O2", Customer("C-2"), lines: [Line(unitPrice: 1000m)])),
            Priced(Order("O3", Customer("C-1", CustomerTier.Gold), lines: [Line(unitPrice: 1000m)])),
        };

        var tiers = SalesQueries.SalesByTier(orders);

        Assert.Equal([CustomerTier.Standard, CustomerTier.Gold], tiers.Select(t => t.Tier));
        Assert.Equal(new TierSales(CustomerTier.Gold, 1, 2, 1800m, 200m), tiers[1]);
    }

    [Fact]
    public void PromoCodes_CountsAppliedIgnoredAndDiscount()
    {
        var orders = new[]
        {
            Priced(Order("O1", promo: "SAVE10", lines: [Line(unitPrice: 1000m)])),
            Priced(Order("O2", promo: "SAVE10", lines: [Line(unitPrice: 2000m)])),
            Priced(Order("O3", promo: "FLAT500", lines: [Line(unitPrice: 100m)])),
            Priced(Order("O4", promo: "BOGUS")),
            Priced(Order("O5")),
        };

        var promos = SalesQueries.PromoCodes(orders);

        Assert.Equal(
            [new PromoUsage("SAVE10", 2, 0, 300m), new PromoUsage("BOGUS", 0, 1, 0m), new PromoUsage("FLAT500", 0, 1, 0m)],
            promos);
    }

    [Fact]
    public void Summarize_TotalsEverything()
    {
        var summary = SalesQueries.Summarize(Sample, recordsRead: 6, rejected: 2);

        Assert.Equal(6, summary.RecordsRead);
        Assert.Equal(4, summary.OrdersProcessed);
        Assert.Equal(2, summary.OrdersRejected);
        Assert.Equal(3, summary.Customers);
        Assert.Equal(9, summary.UnitsSold);
        Assert.Equal(1550m, summary.GrossSales);
        Assert.Equal(1550m, summary.Revenue);
        Assert.Equal(387.50m, summary.AverageOrderValue);
        Assert.Equal(new DateOnly(2026, 11, 23), summary.FirstDay);
        Assert.Equal(new DateOnly(2026, 11, 26), summary.LastDay);
    }

    [Fact]
    public void Summarize_PartsAddUpToRevenue()
    {
        var orders = new[]
        {
            Priced(Order("O1", Customer("C-1", CustomerTier.Gold), promo: "SAVE10", lines: [Line("A", 12, 99.99m)])),
            Priced(Order("O2", lines: [Line("B", 1, 15_000m)])),
        };

        var s = SalesQueries.Summarize(orders, 2, 0);

        Assert.Equal(s.GrossSales - s.Discounts, s.NetSales);
        Assert.Equal(s.NetSales + s.Shipping + s.Tax, s.Revenue);
    }

    [Fact]
    public void AllQueries_HandleNoOrders()
    {
        var summary = SalesQueries.Summarize([], 3, 3);

        Assert.Equal(0m, summary.AverageOrderValue);
        Assert.Null(summary.FirstDay);
        Assert.Empty(SalesQueries.TopCustomers([], 5));
        Assert.Empty(SalesQueries.SalesPerDay([]));
        Assert.Empty(SalesQueries.TopProducts([], 5));
        Assert.Empty(SalesQueries.SalesByTier([]));
        Assert.Empty(SalesQueries.PromoCodes([]));
        Assert.Empty(SalesQueries.OrderTotals([]));
    }

    [Fact]
    public void OrderTotals_SortedByTimeThenId()
    {
        var totals = SalesQueries.OrderTotals(Sample.Reverse());

        Assert.Equal(["O1", "O2", "O3", "O4"], totals.Select(t => t.OrderId));
        Assert.Equal(new OrderTotal("O2", new DateOnly(2026, 11, 23), "C-B", 3, 250m, 0m, 0m, 0m, 250m), totals[1]);
    }

    [Fact]
    public void TopQueries_NegativeCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesQueries.TopCustomers(Sample, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesQueries.TopProducts(Sample, -1));
    }
}
