namespace eShop.BuildingBlocks.Core.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, Exception? innerException = null)
        : base(message, 404, "Not Found", innerException)
    {
    }

    public NotFoundException(string resourceName, object key)
        : base($"{resourceName} ({key}) was not found.", 404, "Not Found")
    {
    }
}
