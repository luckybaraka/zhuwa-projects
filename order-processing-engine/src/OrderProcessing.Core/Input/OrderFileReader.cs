using System.Text.Json;
using System.Text.Json.Serialization;
using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Input;

/// <summary>
/// Reads orders from JSON with System.Text.Json. Each order is deserialized on its own, so
/// one bad record (a number where text belongs, say) is rejected without losing the
/// rest of the file. Only problems with the file as a whole throw
/// <see cref="OrderFileException"/>.
/// </summary>
/// <remarks>
/// Accepted shapes: a top-level array of orders, or an object with an <c>orders</c> array.
/// Property names are case-insensitive; comments and trailing commas are allowed, and
/// numbers may be written as strings ("4500.00").
/// </remarks>
public static class OrderFileReader
{
    private const string OrdersProperty = "orders";

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    // Each order is deserialized from its own raw JSON text, so these must be as lenient as
    // the document options above, or a comment inside one order would reject that order.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Reads and parses the file at <paramref name="path"/>.</summary>
    /// <exception cref="OrderFileException">The file is missing, unreadable or unusable.</exception>
    public static OrderBatch ReadFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (FileNotFoundException ex)
        {
            throw new OrderFileException($"Input file not found: {path}", ex);
        }
        catch (DirectoryNotFoundException ex)
        {
            throw new OrderFileException($"Input folder not found: {path}", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new OrderFileException($"No permission to read the input file: {path}", ex);
        }
        catch (IOException ex)
        {
            throw new OrderFileException($"The input file could not be read: {path} ({ex.Message})", ex);
        }

        return Parse(json, Path.GetFileName(path));
    }

    /// <summary>Parses JSON text that has already been loaded.</summary>
    /// <exception cref="OrderFileException">The text is empty, not JSON, or the wrong shape.</exception>
    public static OrderBatch Parse(string json, string sourceName = "input")
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(sourceName);

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new OrderFileException($"{sourceName} is empty.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
        }
        catch (JsonException ex)
        {
            throw new OrderFileException(
                $"{sourceName} is not valid JSON (line {ex.LineNumber + 1}, position {ex.BytePositionInLine + 1}).", ex);
        }

        using (document)
        {
            var orders = FindOrdersArray(document.RootElement, sourceName);
            var records = new List<OrderRecord>();
            var unreadable = new List<RejectedOrder>();

            var position = 0;
            foreach (var element in orders.EnumerateArray())
            {
                position++;
                var outcome = ReadRecord(element, position);
                if (outcome.Record is not null)
                {
                    records.Add(outcome.Record);
                }
                else
                {
                    unreadable.Add(outcome.Rejected!);
                }
            }

            return new OrderBatch(sourceName, records, unreadable);
        }
    }

    private static JsonElement FindOrdersArray(JsonElement root, string sourceName)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, OrdersProperty, StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.Array)
                {
                    return property.Value;
                }
            }
        }

        throw new OrderFileException(
            $"{sourceName} must contain a JSON array of orders, or an object with an \"{OrdersProperty}\" array.");
    }

    private static (OrderRecord? Record, RejectedOrder? Rejected) ReadRecord(JsonElement element, int position)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return (null, Reject(position, null, IssueCodes.RecordEmpty, "The record is null."));
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, Reject(position, null, IssueCodes.RecordMalformed,
                $"Expected an order object but found {DescribeKind(element.ValueKind)}."));
        }

        try
        {
            var dto = element.Deserialize<OrderDto>(SerializerOptions)!;
            return (new OrderRecord(position, dto), null);
        }
        catch (JsonException ex)
        {
            var field = string.IsNullOrEmpty(ex.Path) ? "a field" : $"'{ex.Path.TrimStart('$', '.')}'";
            return (null, Reject(position, TryReadOrderId(element), IssueCodes.RecordMalformed,
                $"The order could not be read: {field} has the wrong type or format."));
        }
    }

    /// <summary>Best effort: lets a malformed record still be reported by its id.</summary>
    private static string? TryReadOrderId(JsonElement order)
    {
        foreach (var property in order.EnumerateObject())
        {
            if (string.Equals(property.Name, nameof(OrderDto.OrderId), StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                return property.Value.GetString()!.Trim();
            }
        }

        return null;
    }

    private static RejectedOrder Reject(int position, string? orderId, string code, string message) =>
        new(position, orderId, [new Issue(code, message)]);

    private static string DescribeKind(JsonValueKind kind) => kind switch
    {
        JsonValueKind.Array => "an array",
        JsonValueKind.String => "a string",
        JsonValueKind.Number => "a number",
        JsonValueKind.True or JsonValueKind.False => "a boolean",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
