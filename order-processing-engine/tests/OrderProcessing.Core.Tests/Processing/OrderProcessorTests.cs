using OrderProcessing.Core.Common;
using OrderProcessing.Core.Input;
using OrderProcessing.Core.Processing;
using OrderProcessing.Core.Reporting;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Processing;

public class OrderProcessorTests
{
    private readonly OrderProcessor _processor = OrderProcessor.CreateDefault(Clock());

    private const string Mixed = """
        [
          { "orderId": "A", "orderDate": "2026-11-24", "customer": { "id": "C-1", "tier": "Diamond" },
            "promoCode": "NOPE", "items": [ { "sku": "S", "name": "S", "quantity": 1, "unitPrice": 100 } ] },
          { "orderId": "B", "orderDate": "bad", "customer": { "id": "C-1" },
            "items": [ { "sku": "S", "quantity": 1, "unitPrice": 100 } ] },
          null,
          { "orderId": "C", "orderDate": "2026-11-25", "customer": { "id": "C-2", "name": "Two" },
            "items": [ { "sku": "S", "name": "S", "quantity": 2, "unitPrice": 100 } ] }
        ]
        """;

    [Fact]
    public void Process_SplitsRecordsIntoPricedAndRejected()
    {
        var result = _processor.Process(OrderFileReader.Parse(Mixed, "mixed.json"));

        Assert.Equal("mixed.json", result.SourceName);
        Assert.Equal(4, result.RecordsRead);
        Assert.Equal(["A", "C"], result.Orders.Select(o => o.Order.Id));
        Assert.Equal([2, 3], result.Rejected.Select(r => r.Position));
    }

    [Fact]
    public void Process_RejectedFromReaderAndValidator_AreMergedInFileOrder()
    {
        var result = _processor.Process(OrderFileReader.Parse(Mixed));

        Assert.Equal(IssueCodes.OrderDateInvalid, result.Rejected[0].Issues[0].Code);
        Assert.Equal(IssueCodes.RecordEmpty, result.Rejected[1].Issues[0].Code);
    }

    [Fact]
    public void Process_CollectsValidationAndPricingWarnings()
    {
        var result = _processor.Process(OrderFileReader.Parse(Mixed));

        Assert.Equal(
            [
                ("A", IssueCodes.CustomerNameMissing),
                ("A", IssueCodes.CustomerTierUnknown),
                ("A", IssueCodes.PromoUnknown),
            ],
            result.Warnings.Select(w => (w.OrderId, w.Issue.Code)));
        Assert.All(result.Warnings, w => Assert.Equal(1, w.Position));
    }

    [Fact]
    public void Process_AppliesThePricingRules()
    {
        var result = _processor.Process(OrderFileReader.Parse(Mixed));

        // 200 + 350 shipping, plus 16% VAT.
        Assert.Equal(638m, result.Orders[1].Total);
    }

    [Fact]
    public void ProcessFile_MissingFile_Throws() =>
        Assert.Throws<OrderFileException>(() => _processor.ProcessFile(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json")));

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new OrderProcessor(null!, OrderProcessing.Core.Pricing.PricingEngine.CreateDefault()));
        Assert.Throws<ArgumentNullException>(() => new OrderProcessor(new OrderProcessing.Core.Validation.OrderValidator(Clock()), null!));
    }

    [Fact]
    public void Build_UsesTheGivenTimeAndTopCount()
    {
        var result = _processor.Process(OrderFileReader.Parse(Mixed));

        var report = SalesReportBuilder.Build(result, Now, topCount: 1);

        Assert.Equal(Now, report.GeneratedAt);
        Assert.Single(report.TopCustomers);
        Assert.Single(report.TopProducts);
        Assert.Equal(2, report.Orders.Count);
        Assert.Equal(2, report.Rejected.Count);
        Assert.Equal(3, report.Warnings.Count);
    }

    [Fact]
    public void Build_ZeroTopCount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesReportBuilder.Build(new ProcessingResult("x", 0, [], [], []), Now, 0));
}
