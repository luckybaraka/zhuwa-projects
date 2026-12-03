using System.Text;

namespace OrderProcessing.Core.Reporting.Output;

/// <summary>Writes rows as aligned plain-text columns. Numeric columns can be right-aligned.</summary>
internal static class TextTable
{
    /// <summary>Cells longer than this are shortened with "..." so tables stay readable.</summary>
    public const int MaxCellWidth = 32;

    /// <param name="output">Where to write.</param>
    /// <param name="headers">Column headings.</param>
    /// <param name="rows">Cell text, one array per row.</param>
    /// <param name="rightAligned">Indexes of columns to right-align (numbers).</param>
    public static void Write(StringBuilder output, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, params int[] rightAligned)
    {
        var cells = rows.Select(row => row.Select(Shorten).ToArray()).ToList();
        var widths = headers
            .Select((header, column) => cells
                .Select(row => column < row.Length ? row[column].Length : 0)
                .Append(header.Length)
                .Max())
            .ToArray();

        WriteRow(output, headers, widths, rightAligned);
        WriteRow(output, [.. widths.Select(width => new string('-', width))], widths, rightAligned);
        foreach (var row in cells)
        {
            WriteRow(output, row, widths, rightAligned);
        }
    }

    private static string Shorten(string cell) =>
        cell.Length <= MaxCellWidth ? cell : string.Concat(cell.AsSpan(0, MaxCellWidth - 3), "...");

    private static void WriteRow(StringBuilder output, IReadOnlyList<string> row, int[] widths, int[] rightAligned)
    {
        var padded = widths.Select((width, column) =>
        {
            var cell = column < row.Count ? row[column] : string.Empty;
            return rightAligned.Contains(column) ? cell.PadLeft(width) : cell.PadRight(width);
        });
        output.Append("  ").AppendLine(string.Join("  ", padded).TrimEnd());
    }
}
