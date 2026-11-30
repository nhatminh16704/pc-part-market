namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class ConflictException(
    string message,
    string? errorCode = null,
    Exception? innerException = null)
    : AppException(message, 409, "Conflict", errorCode, innerException);

