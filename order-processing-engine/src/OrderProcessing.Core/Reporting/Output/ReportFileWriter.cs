using System.Text;

namespace OrderProcessing.Core.Reporting.Output;

/// <summary>
/// Saves report text to disk. Writes to a temporary file first and then moves it into
/// place, so a failure part-way through never leaves a half-written report behind, and
/// an older report at the same path is only replaced by a complete new one.
/// </summary>
public static class ReportFileWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Writes <paramref name="content"/> to <paramref name="path"/>, creating folders as needed.</summary>
    /// <returns>The full path written.</returns>
    /// <exception cref="ReportWriteException">The file could not be written.</exception>
    public static string Save(string path, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ReportWriteException($"'{path}' is not a valid file path.", ex);
        }

        var tempPath = fullPath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, fullPath, overwrite: true);
            return fullPath;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new ReportWriteException($"No permission to write the report to {fullPath}.", ex);
        }
        catch (IOException ex)
        {
            throw new ReportWriteException($"The report could not be written to {fullPath} ({ex.Message})", ex);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort clean-up only; the original error (if any) is what matters.
        }
    }
}
