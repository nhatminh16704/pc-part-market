namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class BadRequestException(string message, Exception? innerException = null)
    : AppException(message, 400, "Bad Request", innerException);
