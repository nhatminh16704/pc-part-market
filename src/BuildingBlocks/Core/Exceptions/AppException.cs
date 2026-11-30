namespace eShop.BuildingBlocks.Core.Exceptions;

public abstract class AppException(string message, int statusCode, string title, Exception? innerException = null)
    : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}
