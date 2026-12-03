namespace OrderProcessing.Core.Common;

/// <summary>
/// A data-quality problem found in an order: a stable machine-readable <see cref="Code"/>
/// (what tests and callers branch on) plus a human-readable <see cref="Message"/>.
/// Issues are values, not exceptions, because bad records are expected in real input.
/// </summary>
public sealed record Issue(string Code, string Message)
{
    public override string ToString() => $"{Code}: {Message}";
}
