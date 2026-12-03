using System.Text.Json;
using Microsoft.Extensions.Time.Testing;

namespace OrderProcessing.ConsoleApp.Tests;

/// <summary>Runs the whole app against real temporary files, with captured output.</summary>
public sealed class OrdersAppTests : IDisposable
{
    private const string ValidOrder = """
        { "orderId": "ORD-1", "orderDate": "2026-11-24T10:00:00+03:00",
          "customer": { "id": "C-1", "name": "Amina Otieno", "tier": "Gold" },
          "items": [ { "sku": "KB-100", "name": "Keyboard", "quantity": 1, "unitPrice": 4500 } ] }
        """;

    private const string BadOrder = """{ "orderId": "ORD-2", "customer": { "id": "C-2" }, "items": [] }""";

    private readonly string _folder = Directory.CreateTempSubdirectory("orders-app-tests-").FullName;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string Input(string json)
    {
        var path = Path.Combine(_folder, "orders.json");
        File.WriteAllText(path, json);
        return path;
    }

    private string InFolder(string name) => Path.Combine(_folder, name);

    private int Run(params string[] args) => new OrdersApp(_output, _error, _clock).Run(args);

    [Fact]
    public void ValidFile_SavesTextReportAndPrintsSummary()
    {
        var report = InFolder("report.txt");

        var exit = Run(Input($"[{ValidOrder}, {BadOrder}]"), "--out", report);

        Assert.Equal(ExitCodes.Success, exit);
        Assert.Empty(_error.ToString());
        var text = File.ReadAllText(report);
        Assert.Contains("ORDER PROCESSING REPORT", text, StringComparison.Ordinal);
        Assert.Contains("Generated   : 2026-12-03 09:00 UTC", text, StringComparison.Ordinal);

        var output = _output.ToString();
        Assert.Contains("Read 2 records from orders.json: 1 processed, 1 rejected, 0 warnings.", output, StringComparison.Ordinal);
        Assert.Contains("Top customer: Amina Otieno (C-1), KES 5,104.00.", output, StringComparison.Ordinal); // (4,050 + 350) × 1.16
        Assert.Contains("Rejected ORD-2: The order has no orderDate. (+1 more)", output, StringComparison.Ordinal);
        Assert.Contains($"Report saved to {report}", output, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonOut_SavesJsonReport()
    {
        var report = InFolder("report.json");

        Assert.Equal(ExitCodes.Success, Run(Input($"[{ValidOrder}]"), "--out", report));

        using var document = JsonDocument.Parse(File.ReadAllText(report));
        Assert.Equal(1, document.RootElement.GetProperty("summary").GetProperty("ordersProcessed").GetInt32());
    }

    [Fact]
    public void Strict_WithRejectedRecords_StillSavesButExitsWith4()
    {
        var report = InFolder("report.txt");

        var exit = Run(Input($"[{ValidOrder}, {BadOrder}]"), "--out", report, "--strict");

        Assert.Equal(ExitCodes.RejectedRecords, exit);
        Assert.True(File.Exists(report));
    }

    [Fact]
    public void Strict_WithCleanFile_ExitsWith0() =>
        Assert.Equal(ExitCodes.Success, Run(Input($"[{ValidOrder}]"), "--out", InFolder("r.txt"), "--strict"));

    [Fact]
    public void NoValidOrders_StillSavesReport()
    {
        var exit = Run(Input($"[{BadOrder}]"), "--out", InFolder("r.txt"));

        Assert.Equal(ExitCodes.Success, exit);
        Assert.DoesNotContain("Top customer", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void MissingInputFile_ExitsWith2()
    {
        var exit = Run(InFolder("nope.json"), "--out", InFolder("r.txt"));

        Assert.Equal(ExitCodes.InputError, exit);
        Assert.Contains("Error: Input file not found", _error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(InFolder("r.txt")));
    }

    [Fact]
    public void InvalidJson_ExitsWith2() =>
        Assert.Equal(ExitCodes.InputError, Run(Input("{ not json"), "--out", InFolder("r.txt")));

    [Fact]
    public void ReportPathIsAFolder_ExitsWith3()
    {
        var folder = InFolder("taken");
        Directory.CreateDirectory(folder);

        var exit = Run(Input($"[{ValidOrder}]"), "--out", folder);

        Assert.Equal(ExitCodes.OutputError, exit);
        Assert.StartsWith("Error: ", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BadArguments_ExitWith1AndShowUsage()
    {
        var exit = Run("--top", "0");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("Error: --top needs a whole number", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains("Usage: orders", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Help_PrintsUsageAndExitsWith0()
    {
        Assert.Equal(ExitCodes.Success, Run("--help"));
        Assert.Contains("Usage: orders", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new OrdersApp(null!, _error, _clock));
        Assert.Throws<ArgumentNullException>(() => new OrdersApp(_output, null!, _clock));
        Assert.Throws<ArgumentNullException>(() => new OrdersApp(_output, _error, null!));
    }
}
