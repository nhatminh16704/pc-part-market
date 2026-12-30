using Elastic.Clients.Elasticsearch;
using eShop.Catalog.API.Grpc;
using CatalogGrpc = eShop.Catalog.API.Grpc.Catalog;
using InventoryGrpc = eShop.Inventory.API.Grpc.Inventory;
using eShop.BuildingBlocks.Web.Rbac;
using eShop.Search.API.Infrastructure;
using eShop.Search.API.Services;
using eShop.ServiceDefaults;
using Microsoft.Extensions.Options;

namespace eShop.Search.API.Extensions;

public sealed class ElasticsearchOptions
{
    public const string SectionName = "Elasticsearch";
    public string Url { get; set; } = "http://localhost:9200";
    public string ProductAlias { get; set; } = "products";
}

public sealed class KafkaOptions
{
    public const string SectionName = "Kafka";
    public string BootstrapServers { get; set; } = "localhost:9094";
    public string GroupId { get; set; } = "search-indexer";
}

public sealed class DebeziumOptions
{
    public const string SectionName = "Debezium";
    public string Url { get; set; } = "http://localhost:8083";
    public string? PostgresPassword { get; set; }
    public bool AutoRegister { get; set; } = true;
}

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();
        builder.AddRbacAuthorization();
        builder.Services.AddOpenApi();

        builder.Services.Configure<ElasticsearchOptions>(
            builder.Configuration.GetSection(ElasticsearchOptions.SectionName));
        builder.Services.Configure<KafkaOptions>(
            builder.Configuration.GetSection(KafkaOptions.SectionName));
        builder.Services.Configure<DebeziumOptions>(
            builder.Configuration.GetSection(DebeziumOptions.SectionName));
        builder.Services.AddHttpClient("debezium");

        var catalogGrpcUrl = builder.Configuration["Catalog:GrpcUrl"] ?? "http://localhost:5232";
        builder.Services.AddGrpcClient<CatalogGrpc.CatalogClient>(client =>
        {
            client.Address = new Uri(catalogGrpcUrl);
        });

        var inventoryGrpcUrl = builder.Configuration["Inventory:GrpcUrl"] ?? "http://localhost:5259";
        builder.Services.AddGrpcClient<InventoryGrpc.InventoryClient>(client =>
        {
            client.Address = new Uri(inventoryGrpcUrl);
        });

        var aiGrpcUrl = builder.Configuration["AI:GrpcUrl"] ?? "http://localhost:5250";
#pragma warning disable EXTEXP0001
        builder.Services.AddGrpcClient<eShop.AIService.Grpc.EmbeddingService.EmbeddingServiceClient>(client =>
        {
            client.Address = new Uri(aiGrpcUrl);
        })
        .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        builder.Services.AddScoped<SearchQueryEmbeddingService>();

        builder.Services.AddSingleton<ElasticsearchClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<ElasticsearchOptions>>().Value;
            var settings = new ElasticsearchClientSettings(new Uri(options.Url))
                .DefaultIndex(options.ProductAlias);
            return new ElasticsearchClient(settings);
        });

        builder.Services.AddScoped<ElasticIndexManager>();
        builder.Services.AddHostedService<SearchBootstrapService>();
        builder.Services.AddHostedService<CatalogCdcConsumerService>();
    }
}
