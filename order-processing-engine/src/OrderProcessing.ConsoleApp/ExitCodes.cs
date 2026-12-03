namespace OrderProcessing.ConsoleApp;

/// <summary>Process exit codes, so scripts and CI can tell what went wrong.</summary>
internal static class ExitCodes
{
    public const int Success = 0;

    /// <summary>The command line was wrong (unknown option, missing input file name, ...).</summary>
    public const int Usage = 1;

    /// <summary>The input file was missing, unreadable, or not a list of orders.</summary>
    public const int InputError = 2;

    /// <summary>The report could not be saved.</summary>
    public const int OutputError = 3;

    /// <summary>With --strict: the report was saved, but some records were rejected.</summary>
    public const int RejectedRecords = 4;
}
