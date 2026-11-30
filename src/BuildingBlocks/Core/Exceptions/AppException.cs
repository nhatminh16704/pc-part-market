namespace eShop.BuildingBlocks.Core.Exceptions;

public abstract class AppException(
    string message,
    int statusCode,
    string title,
    string? errorCode = null,
    Exception? innerException = null)
    : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
    public string? ErrorCode { get; } = errorCode;
}

