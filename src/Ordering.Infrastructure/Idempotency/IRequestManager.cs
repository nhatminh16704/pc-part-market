namespace eShop.Ordering.Infrastructure.Idempotency;

public interface IRequestManager
{
    Task<bool> ExistAsync(Guid id);

    Task CreateRequestForCommandAsync<T>(Guid id);

    Task<bool> TryCreateRequestForCommandAsync<T>(Guid id, CancellationToken cancellationToken = default);
}
