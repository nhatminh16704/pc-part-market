using Elastic.Clients.Elasticsearch;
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

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();
        builder.Services.AddOpenApi();

        builder.Services.Configure<ElasticsearchOptions>(
            builder.Configuration.GetSection(ElasticsearchOptions.SectionName));
        builder.Services.Configure<KafkaOptions>(
            builder.Configuration.GetSection(KafkaOptions.SectionName));

        builder.Services.AddSingleton<ElasticsearchClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<ElasticsearchOptions>>().Value;
            var settings = new ElasticsearchClientSettings(new Uri(options.Url))
                .DefaultIndex(options.ProductAlias);
            return new ElasticsearchClient(settings);
        });
    }
}
