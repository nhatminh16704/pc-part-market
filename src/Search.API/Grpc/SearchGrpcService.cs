using System.Text.Json;
using Elastic.Clients.Elasticsearch;
using eShop.Search.API.Extensions;
using eShop.Search.API.Features.Search;
using eShop.Search.API.Services;
using Grpc.Core;
using Microsoft.Extensions.Options;
using HttpSearchProductsResponse = eShop.Search.API.Features.Search.SearchProductsResponse;

namespace eShop.Search.API.Grpc;

public sealed class SearchGrpcService(
    ElasticsearchClient client,
    SearchQueryEmbeddingService embeddingService,
    IOptions<ElasticsearchOptions> options) : Search.SearchBase
{
    public override async Task<SearchProductsResponse> SearchProducts(
        SearchProductsRequest request,
        ServerCallContext context)
    {
        var specs = request.Specs.Count > 0
            ? new Dictionary<string, string>(request.Specs, StringComparer.OrdinalIgnoreCase)
            : null;

        var queryRequest = new SearchProductsQueryRequest(
            Keyword: string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword,
            Category: string.IsNullOrWhiteSpace(request.Category) ? null : request.Category,
            Brand: string.IsNullOrWhiteSpace(request.Brand) ? null : request.Brand,
            MinPrice: request.HasMinPrice ? request.MinPrice : null,
            MaxPrice: request.HasMaxPrice ? request.MaxPrice : null,
            GpuVendor: string.IsNullOrWhiteSpace(request.GpuVendor) ? null : request.GpuVendor,
            InStock: request.HasInStock ? request.InStock : null,
            Specs: specs,
            SortBy: string.IsNullOrWhiteSpace(request.SortBy) ? null : request.SortBy,
            PageIndex: request.PageIndex,
            PageSize: request.PageSize);

        var okResult = await SearchEndpoints.ExecuteSearchAsync(
            client,
            embeddingService,
            options,
            queryRequest,
            context.CancellationToken);

        HttpSearchProductsResponse body = okResult.Value!;

        var response = new SearchProductsResponse
        {
            PageIndex = body.PageIndex,
            PageSize = body.PageSize,
            Count = body.Count
        };

        foreach (var item in body.Data)
        {
            var protoItem = new SearchProductItem
            {
                Id = item.Id,
                Name = item.Name,
                SeoName = item.SeoName,
                BrandId = item.BrandId ?? string.Empty,
                BrandName = item.BrandName ?? string.Empty,
                BrandSeoName = item.BrandSeoName ?? string.Empty,
                CategoryId = item.CategoryId,
                CategoryName = item.CategoryName,
                CategorySeoName = item.CategorySeoName,
                MainImageUrl = item.MainImageUrl ?? string.Empty,
                DefaultVariantId = item.DefaultVariantId ?? string.Empty,
                Price = item.Price,
                MaxPrice = item.MaxPrice,
                WarrantyMonths = item.WarrantyMonths,
                InStock = item.InStock,
                GpuVendor = item.GpuVendor ?? string.Empty,
                SpecificationsJson = item.Specifications is not null ? JsonSerializer.Serialize(item.Specifications) : string.Empty,
                SpecsNormalizedJson = item.SpecsNormalized is not null ? JsonSerializer.Serialize(item.SpecsNormalized) : string.Empty
            };
            protoItem.Skus.AddRange(item.Skus);
            response.Items.Add(protoItem);
        }

        return response;
    }
}
