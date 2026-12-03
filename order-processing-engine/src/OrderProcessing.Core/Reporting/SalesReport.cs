using OrderProcessing.Core.Input;
using OrderProcessing.Core.Processing;

namespace OrderProcessing.Core.Reporting;

/// <summary>The complete report. Built by <see cref="SalesReportBuilder"/>, printed by a formatter.</summary>
public sealed record SalesReport(
    string Source,
    DateTimeOffset GeneratedAt,
    ReportSummary Summary,
    IReadOnlyList<CustomerSales> TopCustomers,
    IReadOnlyList<DailySales> SalesPerDay,
    IReadOnlyList<ProductSales> TopProducts,
    IReadOnlyList<TierSales> SalesByTier,
    IReadOnlyList<PromoUsage> PromoCodes,
    IReadOnlyList<OrderTotal> Orders,
    IReadOnlyList<RejectedOrder> Rejected,
    IReadOnlyList<OrderWarning> Warnings);
