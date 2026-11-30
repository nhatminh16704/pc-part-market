namespace eShop.BuildingBlocks.Core.Exceptions;

public abstract class AppException(string message, int statusCode, string title, Exception? innerException = null)
    : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class BadRequestException(string message, Exception? innerException = null)
    : AppException(message, 400, "Bad Request", innerException);

public sealed class ForbiddenException(string message = "You do not have permission to perform this action.", Exception? innerException = null)
    : AppException(message, 403, "Forbidden", innerException);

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

public sealed class ConflictException(string message, Exception? innerException = null)
    : AppException(message, 409, "Conflict", innerException);

