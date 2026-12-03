namespace OrderProcessing.Core.Common;

/// <summary>Stable codes for every issue the engine can report.</summary>
public static class IssueCodes
{
    // Record-level problems: the record could not be read as an order at all.
    public const string RecordEmpty = "RECORD_EMPTY";
    public const string RecordMalformed = "RECORD_MALFORMED";

    // Errors: the order is rejected and left out of every total.
    public const string OrderIdMissing = "ORDER_ID_MISSING";
    public const string OrderIdDuplicate = "ORDER_ID_DUPLICATE";
    public const string OrderDateMissing = "ORDER_DATE_MISSING";
    public const string OrderDateInvalid = "ORDER_DATE_INVALID";
    public const string OrderDateInFuture = "ORDER_DATE_IN_FUTURE";
    public const string CurrencyUnsupported = "CURRENCY_UNSUPPORTED";
    public const string CustomerMissing = "CUSTOMER_MISSING";
    public const string CustomerIdMissing = "CUSTOMER_ID_MISSING";
    public const string ItemsMissing = "ITEMS_MISSING";
    public const string ItemEmpty = "ITEM_EMPTY";
    public const string SkuMissing = "SKU_MISSING";
    public const string QuantityMissing = "QUANTITY_MISSING";
    public const string QuantityNotPositive = "QUANTITY_NOT_POSITIVE";
    public const string QuantityNotWhole = "QUANTITY_NOT_WHOLE";
    public const string QuantityTooLarge = "QUANTITY_TOO_LARGE";
    public const string PriceMissing = "PRICE_MISSING";
    public const string PriceNegative = "PRICE_NEGATIVE";

    // Warnings: the order is still processed, with a safe default applied.
    public const string CustomerNameMissing = "CUSTOMER_NAME_MISSING";
    public const string CustomerTierUnknown = "CUSTOMER_TIER_UNKNOWN";
    public const string ProductNameMissing = "PRODUCT_NAME_MISSING";
    public const string PromoUnknown = "PROMO_UNKNOWN";
    public const string PromoNotEligible = "PROMO_NOT_ELIGIBLE";
}
