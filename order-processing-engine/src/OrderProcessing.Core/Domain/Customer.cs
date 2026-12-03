using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Domain;

/// <summary>The customer an order belongs to. Customers are identified by <see cref="Id"/>.</summary>
public sealed record Customer
{
    public Customer(string id, string name, CustomerTier tier)
    {
        Id = Guard.NotBlank(id, nameof(id));
        Name = Guard.NotBlank(name, nameof(name));
        Tier = Enum.IsDefined(tier)
            ? tier
            : throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown customer tier.");
    }

    public string Id { get; }

    public string Name { get; }

    public CustomerTier Tier { get; }
}
