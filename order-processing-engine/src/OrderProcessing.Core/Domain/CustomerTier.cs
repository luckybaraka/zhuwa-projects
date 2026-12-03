namespace OrderProcessing.Core.Domain;

/// <summary>Loyalty tier. Drives the tier discount pricing rule.</summary>
public enum CustomerTier
{
    Standard = 0,
    Silver = 1,
    Gold = 2,
}
