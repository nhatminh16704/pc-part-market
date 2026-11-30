namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, string? errorCode = null, Exception? innerException = null)
        : base(message, 404, "Not Found", errorCode, innerException)
    {
    }

    public NotFoundException(string resourceName, object key, string? errorCode = null)
        : base($"{resourceName} ({key}) was not found.", 404, "Not Found", errorCode)
    {
    }
}

