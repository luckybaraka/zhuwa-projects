using OrderProcessing.Core.Input;
using OrderProcessing.Core.Pricing;
using OrderProcessing.Core.Validation;

namespace OrderProcessing.Core.Processing;

/// <summary>
/// The pipeline: read → validate → price. Each step is a separate class with one job; this
/// class only connects them and gathers the results.
/// </summary>
public sealed class OrderProcessor
{
    private readonly OrderValidator _validator;
    private readonly PricingEngine _pricing;

    public OrderProcessor(OrderValidator validator, PricingEngine pricing)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(pricing);
        _validator = validator;
        _pricing = pricing;
    }

    /// <summary>A processor with the standard pricing rules.</summary>
    public static OrderProcessor CreateDefault(TimeProvider clock) =>
        new(new OrderValidator(clock), PricingEngine.CreateDefault());

    /// <exception cref="OrderFileException">The file as a whole cannot be used.</exception>
    public ProcessingResult ProcessFile(string path) => Process(OrderFileReader.ReadFile(path));

    public ProcessingResult Process(OrderBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);

        var validation = _validator.ValidateAll(batch.Records);

        var priced = validation.Accepted
            .Select(accepted => (accepted, priced: _pricing.Price(accepted.Order)))
            .ToList();

        var warnings = priced
            .SelectMany(pair => pair.accepted.Warnings
                .Concat(pair.priced.Notes)
                .Select(issue => new OrderWarning(pair.accepted.Position, pair.accepted.Order.Id, issue)))
            .ToList();

        var rejected = batch.Unreadable
            .Concat(validation.Rejected)
            .OrderBy(rejectedOrder => rejectedOrder.Position)
            .ToList();

        return new ProcessingResult(
            batch.SourceName,
            batch.TotalRecords,
            [.. priced.Select(pair => pair.priced)],
            rejected,
            warnings);
    }
}
