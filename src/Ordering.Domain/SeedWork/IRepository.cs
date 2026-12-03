namespace eShop.Ordering.Domain.Seedwork;

public interface IRepository<T> where T : IAggregateRoot
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
