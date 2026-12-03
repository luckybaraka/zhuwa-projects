using System.Text.Json;
using OrderProcessing.Core.Input;
using OrderProcessing.Core.Processing;
using OrderProcessing.Core.Reporting;
using OrderProcessing.Core.Reporting.Output;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Reporting;

public sealed class ReportOutputTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"order-report-tests-{Guid.NewGuid():N}");

    private static SalesReport Report(string json)
    {
        var result = OrderProcessor.CreateDefault(Clock()).Process(OrderFileReader.Parse(json, "test.json"));
        return SalesReportBuilder.Build(result, Now);
    }

    private static readonly SalesReport Sample = Report("""
        [
          { "orderId": "ORD-1", "orderDate": "2026-11-24T10:00:00+03:00",
            "customer": { "id": "C-1", "name": "Amina Otieno", "tier": "Gold" }, "promoCode": "SAVE10",
            "items": [ { "sku": "KB-100", "name": "Keyboard", "quantity": 10, "unitPrice": 4500 } ] },
          { "orderId": "ORD-2", "orderDate": "nope", "customer": { "id": "C-2" },
            "items": [ { "sku": "A", "quantity": 1, "unitPrice": 1 } ] },
          { "orderDate": "2026-11-24", "customer": { "id": "C-2" }, "items": [] },
          { "orderId": "ORD-3", "orderDate": "2026-11-25", "customer": { "id": "C-3" },
            "items": [ { "sku": "MS-200", "quantity": 1, "unitPrice": 1800 } ] }
        ]
        """);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Text_HasEverySection()
    {
        var text = new TextReportFormatter().Render(Sample);

        foreach (var heading in new[]
        {
            "ORDER PROCESSING REPORT", "1. SUMMARY", "2. TOP 2 CUSTOMERS", "3. SALES PER DAY", "4. TOP 2 PRODUCTS",
            "5. SALES BY CUSTOMER TIER", "6. PROMO CODES", "7. ORDER TOTALS", "8. REJECTED RECORDS (2)", "9. WARNINGS (2)",
        })
        {
            Assert.Contains(heading, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Text_ShowsHeaderAndKeyFigures()
    {
        var text = new TextReportFormatter().Render(Sample);

        Assert.Contains("Source file : test.json", text, StringComparison.Ordinal);
        Assert.Contains("Generated   : 2026-12-03 09:00 UTC", text, StringComparison.Ordinal);
        Assert.Contains("Period      : 2026-11-24 to 2026-11-25", text, StringComparison.Ordinal);
        Assert.Contains("KES 40,547.80", text, StringComparison.Ordinal); // 38,053.80 + 2,494.00
        Assert.Contains("Amina Otieno", text, StringComparison.Ordinal);
        Assert.Contains("38,053.80", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_ListsRejectedRecordsWithEveryReason()
    {
        var text = new TextReportFormatter().Render(Sample);

        Assert.Contains("ORD-2 (record #2)", text, StringComparison.Ordinal);
        Assert.Contains("ORDER_DATE_INVALID", text, StringComparison.Ordinal);
        Assert.Contains("record #3 (no order id)", text, StringComparison.Ordinal);
        Assert.Contains("ORDER_ID_MISSING", text, StringComparison.Ordinal);
        Assert.Contains("ITEMS_MISSING", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_RightAlignsNumberColumns()
    {
        var lines = new TextReportFormatter().Render(Sample).Split(Environment.NewLine);

        var totalsHeader = Array.FindIndex(lines, l => l.TrimStart().StartsWith("Order ", StringComparison.Ordinal));
        var first = lines[totalsHeader + 2];
        var second = lines[totalsHeader + 3];
        Assert.Equal(first.Length, second.Length);
        Assert.EndsWith("38,053.80", first, StringComparison.Ordinal);
        Assert.EndsWith(" 2,494.00", second, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_EmptyReport_SaysNone()
    {
        var text = new TextReportFormatter().Render(Report("[]"));

        Assert.Contains("Period      : no valid orders", text, StringComparison.Ordinal);
        Assert.Contains("(none)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_LongNamesAreShortened()
    {
        var report = Report($$"""
            [ { "orderId": "O", "orderDate": "2026-11-24", "customer": { "id": "C", "name": "{{new string('N', 60)}}" },
                "items": [ { "sku": "S", "quantity": 1, "unitPrice": 1 } ] } ]
            """);

        var text = new TextReportFormatter().Render(report);

        Assert.Contains(new string('N', 29) + "...", text, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('N', 33), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_IsValidAndCamelCasedWithEnumNames()
    {
        var json = new JsonReportFormatter().Render(Sample);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("test.json", root.GetProperty("source").GetString());
        Assert.Equal(2, root.GetProperty("summary").GetProperty("ordersProcessed").GetInt32());
        Assert.Equal(40_547.80m, root.GetProperty("summary").GetProperty("revenue").GetDecimal());
        Assert.Equal("Gold", root.GetProperty("topCustomers")[0].GetProperty("tier").GetString());
        Assert.Equal("2026-11-24", root.GetProperty("salesPerDay")[0].GetProperty("date").GetString());
        Assert.Equal(2, root.GetProperty("rejected").GetArrayLength());
        Assert.Equal("ORDER_DATE_INVALID", root.GetProperty("rejected")[0].GetProperty("issues")[0].GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("report.json", ReportFormat.Json)]
    [InlineData("REPORT.JSON", ReportFormat.Json)]
    [InlineData("report.txt", ReportFormat.Text)]
    [InlineData("report", ReportFormat.Text)]
    public void FromPath_PicksFormatByExtension(string path, ReportFormat expected) =>
        Assert.Equal(expected, ReportFormatters.FromPath(path));

    [Theory]
    [InlineData(ReportFormat.Text, typeof(TextReportFormatter))]
    [InlineData(ReportFormat.Json, typeof(JsonReportFormatter))]
    public void For_ReturnsMatchingFormatter(ReportFormat format, Type expected)
    {
        var formatter = ReportFormatters.For(format);

        Assert.IsType(expected, formatter);
        Assert.Equal(format, formatter.Format);
    }

    [Fact]
    public void For_UnknownFormat_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportFormatters.For((ReportFormat)9));

    [Fact]
    public void Save_CreatesFoldersAndWritesUtf8WithoutBom()
    {
        var path = Path.Combine(_folder, "nested", "report.txt");

        var saved = ReportFileWriter.Save(path, "Ksh – report");

        Assert.Equal(Path.GetFullPath(path), saved);
        var bytes = File.ReadAllBytes(saved);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal("Ksh – report", File.ReadAllText(saved));
    }

    [Fact]
    public void Save_ReplacesAnExistingReport_AndLeavesNoTempFile()
    {
        var path = Path.Combine(_folder, "report.txt");
        ReportFileWriter.Save(path, "old");

        ReportFileWriter.Save(path, "new");

        Assert.Equal("new", File.ReadAllText(path));
        Assert.Equal(["report.txt"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public void Save_WhenTargetIsAFolder_ThrowsReportWriteException()
    {
        var path = Path.Combine(_folder, "is-a-folder");
        Directory.CreateDirectory(path);

        var ex = Assert.Throws<ReportWriteException>(() => ReportFileWriter.Save(path, "x"));

        Assert.NotNull(ex.InnerException);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Save_InvalidPath_ThrowsReportWriteException() =>
        Assert.Throws<ReportWriteException>(() => ReportFileWriter.Save("bad\0name.txt", "x"));
}
