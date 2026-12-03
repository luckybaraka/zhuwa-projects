using OrderProcessing.Core.Processing;

namespace OrderProcessing.Core.Reporting;

/// <summary>Builds the full <see cref="SalesReport"/> from a processing result.</summary>
public static class SalesReportBuilder
{
    public const int DefaultTopCount = 5;

    /// <param name="result">What came out of processing the input.</param>
    /// <param name="generatedAt">Timestamp printed on the report (passed in so tests are repeatable).</param>
    /// <param name="topCount">How many customers and products the "top" sections list.</param>
    public static SalesReport Build(ProcessingResult result, DateTimeOffset generatedAt, int topCount = DefaultTopCount)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topCount);

        var orders = result.Orders;
        return new SalesReport(
            result.SourceName,
            generatedAt,
            SalesQueries.Summarize(orders, result.RecordsRead, result.Rejected.Count),
            SalesQueries.TopCustomers(orders, topCount),
            SalesQueries.SalesPerDay(orders),
            SalesQueries.TopProducts(orders, topCount),
            SalesQueries.SalesByTier(orders),
            SalesQueries.PromoCodes(orders),
            SalesQueries.OrderTotals(orders),
            result.Rejected,
            result.Warnings);
    }
}
