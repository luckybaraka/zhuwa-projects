namespace OrderProcessing.Core.Reporting.Output;

/// <summary>File formats the report can be saved in.</summary>
public enum ReportFormat
{
    /// <summary>Aligned plain-text tables, for people.</summary>
    Text = 0,

    /// <summary>Indented JSON, for other programs.</summary>
    Json = 1,
}

/// <summary>Picks the formatter for a format or file name.</summary>
public static class ReportFormatters
{
    /// <summary>".json" means JSON; anything else (e.g. ".txt") means text.</summary>
    public static ReportFormat FromPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase)
            ? ReportFormat.Json
            : ReportFormat.Text;
    }

    public static IReportFormatter For(ReportFormat format) => format switch
    {
        ReportFormat.Text => new TextReportFormatter(),
        ReportFormat.Json => new JsonReportFormatter(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown report format."),
    };
}
