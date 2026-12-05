namespace GarageFlow.Domain.Common;

public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string ResourceNotFound = "RESOURCE_NOT_FOUND";
    public const string DviTokenInvalid = "DVI_TOKEN_INVALID";
    public const string DviPhoneVerificationFailed = "DVI_PHONE_VERIFICATION_FAILED";
    public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string DuplicateLicensePlate = "DUPLICATE_LICENSE_PLATE";
    public const string DuplicateVin = "DUPLICATE_VIN";
    public const string DuplicateCode = "DUPLICATE_CODE";
    public const string DuplicateSku = "DUPLICATE_SKU";
    public const string BayAlreadyOccupied = "BAY_ALREADY_OCCUPIED";
    public const string RoInvalidStateTransition = "RO_INVALID_STATE_TRANSITION";
    public const string RoCannotCancelAfterWorkStarted = "RO_CANNOT_CANCEL_AFTER_WORK_STARTED";
    public const string AdvisorDiscountLimitExceeded = "ADVISOR_DISCOUNT_LIMIT_EXCEEDED";
    public const string CreditLimitExceeded = "CREDIT_LIMIT_EXCEEDED";
    public const string MandatoryItemCannotDecline = "MANDATORY_ITEM_CANNOT_DECLINE";
    public const string DviQuoteExpired = "DVI_QUOTE_EXPIRED";
    public const string InsufficientStockToIssue = "INSUFFICIENT_STOCK_TO_ISSUE";
    public const string InvalidDomainOperation = "INVALID_DOMAIN_OPERATION";
}
