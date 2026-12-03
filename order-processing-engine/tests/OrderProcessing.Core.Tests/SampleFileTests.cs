using OrderProcessing.Core.Common;
using OrderProcessing.Core.Processing;
using OrderProcessing.Core.Reporting;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests;

/// <summary>
/// End-to-end checks on the committed sample file (samples/orders.json), so the sample
/// report handed in always matches what the code produces.
/// </summary>
public class SampleFileTests
{
    private static readonly string SamplePath = Path.Combine(AppContext.BaseDirectory, "samples", "orders.json");

    private static readonly SalesReport Report = SalesReportBuilder.Build(
        OrderProcessor.CreateDefault(Clock()).ProcessFile(SamplePath), Now);

    [Fact]
    public void Summary_MatchesTheSampleReport()
    {
        var s = Report.Summary;

        Assert.Equal(29, s.RecordsRead);
        Assert.Equal(18, s.OrdersProcessed);
        Assert.Equal(11, s.OrdersRejected);
        Assert.Equal(9, s.Customers);
        Assert.Equal(114, s.UnitsSold);
        Assert.Equal(264_750.00m, s.GrossSales);
        Assert.Equal(32_535.00m, s.Discounts);
        Assert.Equal(3_150.00m, s.Shipping);
        Assert.Equal(37_658.40m, s.Tax);
        Assert.Equal(273_023.40m, s.Revenue);
    }

    [Fact]
    public void EveryRecordIsAccountedFor() =>
        Assert.Equal(Report.Summary.RecordsRead, Report.Summary.OrdersProcessed + Report.Rejected.Count);

    [Fact]
    public void TopCustomer_IsAmina() =>
        Assert.Equal(("C-001", 109_498.20m), (Report.TopCustomers[0].CustomerId, Report.TopCustomers[0].TotalSpent));

    [Fact]
    public void SalesPerDay_CoversTheWholeWeek_AndAddsUpToRevenue()
    {
        Assert.Equal(7, Report.SalesPerDay.Count);
        Assert.Equal(Report.Summary.Revenue, Report.SalesPerDay.Sum(d => d.Revenue));
    }

    [Fact]
    public void EachKindOfBadDataIsCaught()
    {
        var codes = Report.Rejected.SelectMany(r => r.Issues).Select(i => i.Code).ToHashSet();

        Assert.Superset(
            new HashSet<string>
            {
                IssueCodes.OrderIdMissing, IssueCodes.OrderDateInvalid, IssueCodes.QuantityNotPositive,
                IssueCodes.PriceNegative, IssueCodes.RecordMalformed, IssueCodes.CurrencyUnsupported,
                IssueCodes.OrderIdDuplicate, IssueCodes.RecordEmpty, IssueCodes.CustomerMissing,
                IssueCodes.QuantityNotWhole, IssueCodes.OrderDateInFuture, IssueCodes.ItemsMissing,
            },
            codes);
    }

    [Fact]
    public void Warnings_CoverEveryDefaultApplied() =>
        Assert.Equal(
            [
                IssueCodes.CustomerTierUnknown, IssueCodes.PromoUnknown, IssueCodes.CustomerNameMissing,
                IssueCodes.ProductNameMissing, IssueCodes.PromoNotEligible,
            ],
            Report.Warnings.Select(w => w.Issue.Code));
}
