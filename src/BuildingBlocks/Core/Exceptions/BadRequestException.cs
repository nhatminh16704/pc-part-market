namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class BadRequestException(
    string message,
    string? errorCode = null,
    Exception? innerException = null)
    : AppException(message, 400, "Bad Request", errorCode, innerException);

