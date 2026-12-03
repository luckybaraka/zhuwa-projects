using OrderProcessing.Core.Domain;

namespace OrderProcessing.Core.Reporting;

// The rows of each report section. Plain immutable records: the LINQ queries build them,
// the formatters print them, and the JSON report serializes them as they are.
// Amounts are KES. "Net sales" excludes shipping and VAT; "total"/"revenue" includes both.

/// <summary>Headline figures for the whole file.</summary>
public sealed record ReportSummary(
    int RecordsRead,
    int OrdersProcessed,
    int OrdersRejected,
    int Customers,
    int UnitsSold,
    decimal GrossSales,
    decimal Discounts,
    decimal NetSales,
    decimal Shipping,
    decimal Tax,
    decimal Revenue,
    decimal AverageOrderValue,
    DateOnly? FirstDay,
    DateOnly? LastDay);

/// <summary>One order's totals, so every figure in the report can be checked by hand.</summary>
public sealed record OrderTotal(
    string OrderId,
    DateOnly Date,
    string CustomerId,
    int Units,
    decimal Gross,
    decimal Discount,
    decimal Shipping,
    decimal Tax,
    decimal Total);

/// <summary>A customer's spending, ranked by <see cref="TotalSpent"/>.</summary>
public sealed record CustomerSales(
    int Rank,
    string CustomerId,
    string Name,
    CustomerTier Tier,
    int Orders,
    int Units,
    decimal TotalSpent,
    decimal AverageOrder);

/// <summary>Sales for one calendar day.</summary>
public sealed record DailySales(DateOnly Date, int Orders, int Units, decimal NetSales, decimal Revenue);

/// <summary>Sales of one product (net of line discounts, before order-level discounts).</summary>
public sealed record ProductSales(string Sku, string Name, int Units, int Orders, decimal NetSales);

/// <summary>Sales and discounts per customer tier.</summary>
public sealed record TierSales(CustomerTier Tier, int Customers, int Orders, decimal NetSales, decimal Discounts);

/// <summary>How often a promo code was used, and what it cost.</summary>
public sealed record PromoUsage(string Code, int Applied, int Ignored, decimal DiscountGiven);
