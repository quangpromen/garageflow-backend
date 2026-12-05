namespace GarageFlow.Domain.Common;

public sealed class DomainException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }

    public DomainException(string errorCode, string message, int statusCode = 422)
        : base(message)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
    }

    public static DomainException NotFound(string message, string errorCode = ErrorCodes.ResourceNotFound)
        => new(errorCode, message, 404);

    public static DomainException Conflict(string errorCode, string message)
        => new(errorCode, message, 409);

    public static DomainException Forbidden(string message, string errorCode = ErrorCodes.Forbidden)
        => new(errorCode, message, 403);

    public static DomainException Unauthorized(string message, string errorCode = ErrorCodes.Unauthorized)
        => new(errorCode, message, 401);

    public static DomainException BusinessRule(string errorCode, string message)
        => new(errorCode, message, 422);
}
