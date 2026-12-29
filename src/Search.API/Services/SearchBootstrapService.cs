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
    private const string ConnectorName = "catalog-postgres-connector";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        await EnsureElasticAliasWithRetryAsync(stoppingToken);

        if (debeziumOptions.Value.AutoRegister)
        {
            await EnsureDebeziumConnectorWithRetryAsync(stoppingToken);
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

    private async Task EnsureDebeziumConnectorWithRetryAsync(CancellationToken stoppingToken)
    {
        var opts = debeziumOptions.Value;
        if (string.IsNullOrWhiteSpace(opts.PostgresPassword))
        {
            logger.LogWarning(
                "Skipping Debezium connector auto-registration because '{Section}:PostgresPassword' is not configured.",
                DebeziumOptions.SectionName);
            return;
        }

        var configPath = Path.IsPathRooted(opts.ConnectorConfigPath)
            ? opts.ConnectorConfigPath
            : Path.Combine(environment.ContentRootPath, opts.ConnectorConfigPath);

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
                using var checkResponse = await client.GetAsync($"{baseUrl}/connectors/{ConnectorName}", stoppingToken);
                if (checkResponse.IsSuccessStatusCode)
                {
                    logger.LogInformation("Debezium connector '{Connector}' is already registered.", ConnectorName);
                    return;
                }

                if (checkResponse.StatusCode != HttpStatusCode.NotFound)
                {
                    logger.LogWarning(
                        "Debezium status check returned {StatusCode} on attempt {Attempt}/10.",
                        checkResponse.StatusCode, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), stoppingToken);
                    continue;
                }

                using var content = new StringContent(payloadJson, Encoding.UTF8, "application/json");
                using var createResponse = await client.PostAsync($"{baseUrl}/connectors", content, stoppingToken);
                if (createResponse.IsSuccessStatusCode || createResponse.StatusCode == HttpStatusCode.Conflict)
                {
                    logger.LogInformation("Registered Debezium connector '{Connector}' successfully.", ConnectorName);
                    return;
                }

                var errorBody = await createResponse.Content.ReadAsStringAsync(stoppingToken);
                logger.LogWarning(
                    "Failed to register Debezium connector (attempt {Attempt}/10, {StatusCode}): {Body}",
                    attempt, createResponse.StatusCode, errorBody);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    "Attempt {Attempt}/10 to register Debezium connector failed: {Message}",
                    attempt, ex.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), stoppingToken);
        }
    }
}
