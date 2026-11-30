namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class ConflictException(string message, Exception? innerException = null)
    : AppException(message, 409, "Conflict", innerException);
