using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Pricing.Rules;

/// <summary>
/// Applies the order's promotion code, if it has one. An unknown code, or one whose minimum
/// spend is not met, is ignored with a warning: the order is still valid, the customer just
/// does not get the discount.
/// </summary>
public sealed class PromoCodeRule : IPricingRule
{
    private readonly Dictionary<string, Promotion> _promotions;

    public PromoCodeRule(IEnumerable<Promotion> promotions)
    {
        ArgumentNullException.ThrowIfNull(promotions);
        _promotions = promotions.ToDictionary(promotion => promotion.Code, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Name on this rule's adjustments; the promo report uses it to find them.</summary>
    public const string RuleName = "Promo code";

    public string Name => RuleName;

    public PricingStage Stage => PricingStage.OrderDiscount;

    public IReadOnlyCollection<Promotion> Promotions => _promotions.Values;

    public void Apply(PriceCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);

        var code = calculation.Order.PromoCode;
        if (code is null)
        {
            return;
        }

        if (!_promotions.TryGetValue(code, out var promotion))
        {
            calculation.AddNote(new Issue(IssueCodes.PromoUnknown, $"Promo code '{code}' is not recognised and was ignored."));
            return;
        }

        if (calculation.Subtotal < promotion.MinimumSubtotal)
        {
            calculation.AddNote(new Issue(IssueCodes.PromoNotEligible,
                $"Promo code '{code}' needs a subtotal of at least {Money.Format(promotion.MinimumSubtotal)} " +
                $"(was {Money.Format(calculation.Subtotal)}) and was not applied."));
            return;
        }

        switch (promotion.Kind)
        {
            case PromotionKind.PercentOff:
                calculation.DiscountOrder(
                    Money.PercentOf(calculation.Subtotal, promotion.Value), Name, $"{code}: {promotion.Value}% off");
                break;
            case PromotionKind.AmountOff:
                calculation.DiscountOrder(promotion.Value, Name, $"{code}: {Money.Format(promotion.Value)} off");
                break;
            case PromotionKind.FreeShipping:
                calculation.WaiveShipping($"promo code {code}");
                break;
            default:
                throw new InvalidOperationException($"Unhandled promotion kind {promotion.Kind}.");
        }
    }
}
