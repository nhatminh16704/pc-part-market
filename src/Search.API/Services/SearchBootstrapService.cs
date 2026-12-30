using System.Net;
using System.Text;
using System.Text.Json;
using eShop.Search.API.Extensions;
using eShop.Search.API.Infrastructure;
using Microsoft.Extensions.Options;

namespace eShop.Search.API.Services;

public sealed class SearchBootstrapService(
    IServiceScopeFactory scopeFactory,
    IHttpClientFactory httpClientFactory,
    IOptions<DebeziumOptions> debeziumOptions,
    IHostEnvironment environment,
    ILogger<SearchBootstrapService> logger) : BackgroundService
{
    private static readonly (string Name, string RelativePath)[] Connectors =
    [
        ("catalog-postgres-connector", "Debezium/catalog-connector.json"),
        ("inventory-postgres-connector", "Debezium/inventory-connector.json")
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        await EnsureElasticAliasWithRetryAsync(stoppingToken);

        if (debeziumOptions.Value.AutoRegister)
        {
            foreach (var (name, relativePath) in Connectors)
            {
                await EnsureDebeziumConnectorWithRetryAsync(name, relativePath, stoppingToken);
            }
        }
    }

    private async Task EnsureElasticAliasWithRetryAsync(CancellationToken stoppingToken)
    {
        for (var attempt = 1; attempt <= 10 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var indexManager = scope.ServiceProvider.GetRequiredService<ElasticIndexManager>();
                await indexManager.EnsureAliasAndIndexAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    "Attempt {Attempt}/10 to ensure Elasticsearch alias failed: {Message}",
                    attempt, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), stoppingToken);
            }
        }
    }

    private async Task EnsureDebeziumConnectorWithRetryAsync(
        string connectorName,
        string relativeConfigPath,
        CancellationToken stoppingToken)
    {
        var opts = debeziumOptions.Value;
        if (string.IsNullOrWhiteSpace(opts.PostgresPassword))
        {
            logger.LogWarning(
                "Skipping Debezium connector '{Connector}' auto-registration because '{Section}:PostgresPassword' is not configured.",
                connectorName,
                DebeziumOptions.SectionName);
            return;
        }

        var configPath = Path.IsPathRooted(relativeConfigPath)
            ? relativeConfigPath
            : Path.Combine(environment.ContentRootPath, relativeConfigPath);

        if (!File.Exists(configPath))
        {
            logger.LogWarning("Debezium connector config file not found at '{Path}'.", configPath);
            return;
        }

        var rawJson = await File.ReadAllTextAsync(configPath, stoppingToken);
        var payloadJson = rawJson.Replace("${env:POSTGRES_PASSWORD}", opts.PostgresPassword, StringComparison.Ordinal);

        // Validate JSON before sending
        using (JsonDocument.Parse(payloadJson)) { }

        var client = httpClientFactory.CreateClient("debezium");
        var baseUrl = opts.Url.TrimEnd('/');

        for (var attempt = 1; attempt <= 10 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                using var checkResponse = await client.GetAsync($"{baseUrl}/connectors/{connectorName}", stoppingToken);
                if (checkResponse.IsSuccessStatusCode)
                {
                    logger.LogInformation("Debezium connector '{Connector}' is already registered.", connectorName);
                    return;
                }

                if (checkResponse.StatusCode != HttpStatusCode.NotFound)
                {
                    logger.LogWarning(
                        "Debezium status check for '{Connector}' returned {StatusCode} on attempt {Attempt}/10.",
                        connectorName, checkResponse.StatusCode, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), stoppingToken);
                    continue;
                }

                using var content = new StringContent(payloadJson, Encoding.UTF8, "application/json");
                using var createResponse = await client.PostAsync($"{baseUrl}/connectors", content, stoppingToken);
                if (createResponse.IsSuccessStatusCode || createResponse.StatusCode == HttpStatusCode.Conflict)
                {
                    logger.LogInformation("Registered Debezium connector '{Connector}' successfully.", connectorName);
                    return;
                }

                var errorBody = await createResponse.Content.ReadAsStringAsync(stoppingToken);
                logger.LogWarning(
                    "Failed to register Debezium connector '{Connector}' (attempt {Attempt}/10, {StatusCode}): {Body}",
                    connectorName, attempt, createResponse.StatusCode, errorBody);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    "Attempt {Attempt}/10 to register Debezium connector '{Connector}' failed: {Message}",
                    attempt, connectorName, ex.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), stoppingToken);
        }
    }
}

