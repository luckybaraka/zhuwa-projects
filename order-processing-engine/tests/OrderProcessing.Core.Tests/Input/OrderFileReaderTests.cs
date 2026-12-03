using OrderProcessing.Core.Common;
using OrderProcessing.Core.Input;

namespace OrderProcessing.Core.Tests.Input;

public class OrderFileReaderTests
{
    private const string OneOrder = """
        { "orderId": "ORD-1", "orderDate": "2026-11-24", "customer": { "id": "C-1" },
          "items": [ { "sku": "A", "quantity": 1, "unitPrice": 10 } ] }
        """;

    [Fact]
    public void Parse_TopLevelArray_ReadsEveryOrder()
    {
        var batch = OrderFileReader.Parse($"[{OneOrder}, {OneOrder}]");

        Assert.Equal(2, batch.Records.Count);
        Assert.Empty(batch.Unreadable);
        Assert.Equal([1, 2], batch.Records.Select(r => r.Position));
    }

    [Fact]
    public void Parse_ObjectWithOrdersArray_ReadsEveryOrder()
    {
        var batch = OrderFileReader.Parse($$"""{ "Orders": [{{OneOrder}}] }""");

        var record = Assert.Single(batch.Records);
        Assert.Equal("ORD-1", record.Order.OrderId);
        Assert.Equal("C-1", record.Order.Customer!.Id);
        Assert.Equal(10m, record.Order.Items![0]!.UnitPrice);
    }

    [Fact]
    public void Parse_PropertyNamesAreCaseInsensitive()
    {
        var batch = OrderFileReader.Parse("""[{ "ORDERID": "X-1", "OrderDate": "2026-11-24" }]""");

        Assert.Equal("X-1", batch.Records[0].Order.OrderId);
    }

    [Fact]
    public void Parse_NumbersWrittenAsStrings_AreAccepted()
    {
        var batch = OrderFileReader.Parse("""[{ "items": [ { "quantity": "3", "unitPrice": "4500.50" } ] }]""");

        var item = batch.Records[0].Order.Items![0]!;
        Assert.Equal(3m, item.Quantity);
        Assert.Equal(4500.50m, item.UnitPrice);
    }

    [Fact]
    public void Parse_CommentsAndTrailingCommas_AreAccepted()
    {
        var batch = OrderFileReader.Parse("""
            [
              // first order
              {
                "orderId": "ORD-1", /* comment inside the order */
                "items": [ { "sku": "A", }, ],
              },
            ]
            """);

        Assert.Empty(batch.Unreadable);
        Assert.Equal("ORD-1", Assert.Single(batch.Records).Order.OrderId);
    }

    [Fact]
    public void Parse_UnknownProperties_AreIgnored()
    {
        var batch = OrderFileReader.Parse("""[{ "orderId": "ORD-1", "salesChannel": "web" }]""");

        Assert.Single(batch.Records);
    }

    [Fact]
    public void Parse_EmptyArray_GivesEmptyBatch()
    {
        var batch = OrderFileReader.Parse("[]");

        Assert.Equal(0, batch.TotalRecords);
    }

    [Fact]
    public void Parse_WrongTypeInOneOrder_RejectsOnlyThatOrder()
    {
        var json = $$"""
            [
              {{OneOrder}},
              { "orderId": "ORD-BAD", "items": [ { "sku": "A", "quantity": "three" } ] },
              {{OneOrder}}
            ]
            """;

        var batch = OrderFileReader.Parse(json);

        Assert.Equal(2, batch.Records.Count);
        var bad = Assert.Single(batch.Unreadable);
        Assert.Equal(2, bad.Position);
        Assert.Equal("ORD-BAD", bad.OrderId);
        var issue = Assert.Single(bad.Issues);
        Assert.Equal(IssueCodes.RecordMalformed, issue.Code);
        Assert.Contains("items[0].quantity", issue.Message, StringComparison.Ordinal);
        Assert.Equal(3, batch.TotalRecords);
    }

    [Fact]
    public void Parse_MalformedOrderWithoutReadableId_HasNoId()
    {
        var batch = OrderFileReader.Parse("""[{ "orderId": 17, "items": "lots" }]""");

        var bad = Assert.Single(batch.Unreadable);
        Assert.Null(bad.OrderId);
        Assert.Equal("record #1", bad.Label);
    }

    [Fact]
    public void Parse_NullRecord_IsRejectedAsEmpty()
    {
        var batch = OrderFileReader.Parse($"[{OneOrder}, null]");

        var bad = Assert.Single(batch.Unreadable);
        Assert.Equal(2, bad.Position);
        Assert.Equal(IssueCodes.RecordEmpty, bad.Issues[0].Code);
    }

    [Theory]
    [InlineData("42", "a number")]
    [InlineData("\"ORD-1\"", "a string")]
    [InlineData("[1, 2]", "an array")]
    [InlineData("true", "a boolean")]
    public void Parse_NonObjectRecord_IsRejectedAsMalformed(string element, string described)
    {
        var batch = OrderFileReader.Parse($"[{element}]");

        var issue = Assert.Single(Assert.Single(batch.Unreadable).Issues);
        Assert.Equal(IssueCodes.RecordMalformed, issue.Code);
        Assert.Contains(described, issue.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n ")]
    public void Parse_EmptyText_Throws(string json)
    {
        var ex = Assert.Throws<OrderFileException>(() => OrderFileReader.Parse(json, "orders.json"));

        Assert.Contains("orders.json is empty", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_InvalidJson_ThrowsWithLineNumberAndKeepsTheCause()
    {
        var ex = Assert.Throws<OrderFileException>(() => OrderFileReader.Parse("[\n{ \"orderId\": \"A\" \n"));

        Assert.Contains("not valid JSON", ex.Message, StringComparison.Ordinal);
        Assert.Contains("line", ex.Message, StringComparison.Ordinal);
        Assert.IsType<System.Text.Json.JsonException>(ex.InnerException, exactMatch: false);
    }

    [Theory]
    [InlineData("{ \"customers\": [] }")]
    [InlineData("{ \"orders\": {} }")]
    [InlineData("\"just text\"")]
    [InlineData("12")]
    public void Parse_WrongShape_Throws(string json)
    {
        var ex = Assert.Throws<OrderFileException>(() => OrderFileReader.Parse(json));

        Assert.Contains("\"orders\" array", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFile_MissingFile_ThrowsOrderFileException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");

        var ex = Assert.Throws<OrderFileException>(() => OrderFileReader.ReadFile(path));

        Assert.Contains("not found", ex.Message, StringComparison.Ordinal);
        Assert.IsType<FileNotFoundException>(ex.InnerException);
    }

    [Fact]
    public void ReadFile_MissingFolder_ThrowsOrderFileException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "orders.json");

        var ex = Assert.Throws<OrderFileException>(() => OrderFileReader.ReadFile(path));

        Assert.IsType<DirectoryNotFoundException>(ex.InnerException);
    }

    [Fact]
    public void ReadFile_ExistingFile_UsesFileNameAsSource()
    {
        var path = Path.Combine(Path.GetTempPath(), $"orders-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, $"[{OneOrder}]");
        try
        {
            var batch = OrderFileReader.ReadFile(path);

            Assert.Equal(Path.GetFileName(path), batch.SourceName);
            Assert.Single(batch.Records);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadFile_BlankPath_ThrowsArgumentException() =>
        Assert.Throws<ArgumentException>(() => OrderFileReader.ReadFile(" "));
}
