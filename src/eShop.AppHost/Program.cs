using eShop.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddForwardedHeaders();

var redis = builder.AddRedis("redis")
    .WithRedisInsight();
var rabbitMq = builder.AddRabbitMQ("eventbus")
    .WithLifetime(ContainerLifetime.Persistent);
var postgres = builder.AddPostgres("postgres")
    .WithImage("paradedb/paradedb")
    .WithImageTag("latest-pg15")
    .WithArgs("-c", "shared_preload_libraries=pg_search")
    .WithEndpoint("tcp", e => e.Port = 5433)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume();

var catalogDb = postgres.AddDatabase("catalogdb");
var identityDb = postgres.AddDatabase("identitydb");
var customerDb = postgres.AddDatabase("customerdb");
var inventoryDb = postgres.AddDatabase("inventorydb");
var orderDb = postgres.AddDatabase("orderingdb");
var paymentDb = postgres.AddDatabase("paymentdb");

var launchProfileName = ShouldUseHttpForEndpoints() ? "http" : "https";

// Services
var identityApi = builder.AddProject<Projects.Identity_API>("identity-api", launchProfileName)
    .WithHttpEndpoint(port: 5244, targetPort: 5244, name: "grpc", isProxied: false)
    .WithExternalHttpEndpoints()
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(identityDb)
    .WithReference(redis)
    .WithHttpHealthCheck("/health");

identityApi
    .WithEnvironment($"Kestrel__Endpoints__{launchProfileName}__Url",
        ReferenceExpression.Create($"{launchProfileName}://localhost:{identityApi.GetEndpoint(launchProfileName).Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5244")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

var identityEndpoint = identityApi.GetEndpoint(launchProfileName);

var customerApi = builder.AddProject<Projects.Customer_API>("customer-api")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(customerDb)
    .WithReference(redis)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

var mediaApi = builder.AddProject<Projects.Media_API>("media-api")
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

var catalogApi = builder.AddProject<Projects.Catalog_API>("catalog-api")
    .WithHttpEndpoint(port: 5232, targetPort: 5232, name: "grpc", isProxied: false)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(catalogDb)
    .WithReference(redis)
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

catalogApi
    .WithEnvironment("Kestrel__Endpoints__http__Url",
        ReferenceExpression.Create($"http://localhost:{catalogApi.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5232")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

var inventoryApi = builder.AddProject<Projects.Inventory_API>("inventory-api")
    .WithEndpoint("http", e => e.IsProxied = false)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(inventoryDb).WaitFor(inventoryDb)
    .WithReference(redis)
    .WithReference(catalogApi).WaitFor(catalogApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

var basketApi = builder.AddProject<Projects.Basket_API>("basket-api")
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(catalogApi)
    .WithReference(inventoryApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithEnvironment("Identity__Url", identityEndpoint);

var orderingApi = builder.AddProject<Projects.Ordering_API>("ordering-api")
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(orderDb).WaitFor(orderDb)
    .WithReference(catalogApi)
    .WithReference(inventoryApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

var paymentApi = builder.AddProject<Projects.Payment_API>("payment-api")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(paymentDb).WaitFor(paymentDb)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

// AI Service (FastAPI / PydanticAI Chatbot)
var aiServiceDir = Path.Combine(builder.AppHostDirectory, "../AIService");
var venvPython = Path.Combine(aiServiceDir, ".venv", OperatingSystem.IsWindows() ? "Scripts/python.exe" : "bin/python");
var pythonExecutable = File.Exists(venvPython) ? venvPython : "python";

var aiService = builder.AddExecutable("ai-service", pythonExecutable, "../AIService", "-m", "uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000")
    .WithHttpEndpoint(port: 8000, targetPort: 8000, name: "http", isProxied: false)
    .WithHttpEndpoint(port: 5250, targetPort: 5250, name: "grpc", isProxied: false)
    .WithExternalHttpEndpoints()
    .WithReference(catalogApi)
    .WithReference(inventoryApi)
    .WithReference(orderingApi)
    .WithReference(redis)
    .WithEnvironment("CATALOG_API_BASE_URL", catalogApi.GetEndpoint("http"))
    .WithEnvironment("INVENTORY_API_BASE_URL", inventoryApi.GetEndpoint("http"))
    .WithEnvironment("ORDERING_API_BASE_URL", orderingApi.GetEndpoint("http"))
    .WithEnvironment("REDIS_URL", redis.Resource.ConnectionStringExpression)
    .WithEnvironment("GRPC_PORT", "5250");

catalogApi.WithEnvironment("AI__GrpcUrl", aiService.GetEndpoint("grpc"));

// API Gateway (YARP Reverse Proxy)
var gateway = builder.AddYarp("gateway")
    .WithEndpoint("http", e => e.Port = 5220)
    .WithExternalHttpEndpoints()
    .ConfigureApiGatewayRoutes(catalogApi, inventoryApi, basketApi, orderingApi, identityApi, customerApi, mediaApi, paymentApi);

var webApp = builder.AddNpmApp("webapp", "../WebApp", "dev")
    .WithHttpEndpoint(port: 5173, env: "PORT")
    .WithExternalHttpEndpoints()
    .WithReference(gateway)
    .WithReference(catalogApi)
    .WithReference(basketApi)
    .WithReference(identityApi)
    .WithReference(customerApi)
    .WithReference(mediaApi)
    .PublishAsDockerFile();

builder.AddNpmApp("adminapp", "../AdminApp", "dev")
    .WithHttpEndpoint(port: 5174, env: "PORT")
    .WithExternalHttpEndpoints()
    .WithReference(gateway)
    .PublishAsDockerFile();

// Identity has a reference to all of the apps for callback urls
identityApi.WithEnvironment("BasketApiClient", basketApi.GetEndpoint("http"))
           .WithEnvironment("OrderingApiClient", orderingApi.GetEndpoint("http"))
           .WithEnvironment("WebAppClient", webApp.GetEndpoint("http"));

builder.Build().Run();

// For test use only.
// Looks for an environment variable that forces the use of HTTP for all the endpoints. We
// are doing this for ease of running the Playwright tests in CI.
static bool ShouldUseHttpForEndpoints()
{
    const string EnvVarName = "ESHOP_USE_HTTP_ENDPOINTS";
    var envValue = Environment.GetEnvironmentVariable(EnvVarName);

    // Attempt to parse the environment variable value; return true if it's exactly "1".
    return int.TryParse(envValue, out int result) && result == 1;
}
