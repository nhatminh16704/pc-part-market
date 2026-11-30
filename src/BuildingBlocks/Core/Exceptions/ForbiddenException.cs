namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class ForbiddenException(
    string message = "You do not have permission to perform this action.",
    string? errorCode = null,
    Exception? innerException = null)
    : AppException(message, 403, "Forbidden", errorCode, innerException);

