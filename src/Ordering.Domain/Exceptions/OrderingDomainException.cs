#nullable enable

using eShop.BuildingBlocks.Core.Exceptions;

namespace eShop.Ordering.Domain.Exceptions;

/// <summary>
/// Exception type for domain exceptions
/// </summary>
public class OrderingDomainException : AppException
{
    public OrderingDomainException()
        : base("A domain rule validation error occurred.", 400, "Bad Request")
    { }

    public OrderingDomainException(string message, string? errorCode = null)
        : base(message, 400, "Bad Request", errorCode)
    { }

    public OrderingDomainException(string message, Exception innerException, string? errorCode = null)
        : base(message, 400, "Bad Request", errorCode, innerException)
    { }
}
