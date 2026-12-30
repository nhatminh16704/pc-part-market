using eShop.Inventory.API.Infrastructure;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.Grpc;

public sealed class InventoryGrpcService(InventoryContext dbContext) : Inventory.InventoryBase
{
    public override async Task<GetVariantAvailabilityResponse> GetVariantAvailability(
        GetVariantAvailabilityRequest request,
        ServerCallContext context)
    {
        var ids = request.VariantIds
            .Select(id => Guid.TryParse(id, out var parsed) ? parsed : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var response = new GetVariantAvailabilityResponse();
        if (ids.Count == 0)
        {
            return response;
        }

        var items = await dbContext.StockItems
            .AsNoTracking()
            .Where(s => ids.Contains(s.VariantId))
            .Select(s => new { s.VariantId, Available = s.QuantityOnHand - s.ReservedQuantity })
            .ToListAsync(context.CancellationToken);

        foreach (var item in items)
        {
            response.Quantities[item.VariantId.ToString()] = Math.Max(0, item.Available);
        }

        return response;
    }
}

