namespace eShop.Ordering.API.Infrastructure.Services;

public interface IInventoryApiClient
{
    Task<Dictionary<Guid, int>> GetAvailabilityAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default);
}

public sealed class InventoryHttpClient(HttpClient httpClient) : IInventoryApiClient
{
    public async Task<Dictionary<Guid, int>> GetAvailabilityAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken = default)
    {
        if (variantIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var response = await httpClient.PostAsJsonAsync(
            "/api/v1/inventory/availability",
            new { VariantIds = variantIds },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<Dictionary<Guid, int>>(cancellationToken)
            ?? new Dictionary<Guid, int>();
    }
}

