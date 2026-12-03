using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderProcessing.Core.Reporting.Output;

/// <summary>
/// Serializes the report with System.Text.Json: camelCase names, enums as text, indented.
/// Amounts stay plain numbers (no currency symbol) so other programs can read them.
/// </summary>
public sealed class JsonReportFormatter : IReportFormatter
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public ReportFormat Format => ReportFormat.Json;

    public string Render(SalesReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, Options) + Environment.NewLine;
    }
}
