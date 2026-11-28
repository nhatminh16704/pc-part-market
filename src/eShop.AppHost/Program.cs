using eShop.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddForwardedHeaders();

var redis = builder.AddRedis("redis")
    .WithRedisInsight();
var rabbitMq = builder.AddRabbitMQ("eventbus")
    .WithLifetime(ContainerLifetime.Persistent);
var postgres = builder.AddPostgres("postgres")
    .WithImage("ankane/pgvector")
    .WithImageTag("latest")
    .WithEndpoint("tcp", e => e.Port = 5433)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume();

var catalogDb = postgres.AddDatabase("catalogdb");
var identityDb = postgres.AddDatabase("identitydb");
var customerDb = postgres.AddDatabase("customerdb");
var orderDb = postgres.AddDatabase("orderingdb");
var webhooksDb = postgres.AddDatabase("webhooksdb");

var launchProfileName = ShouldUseHttpForEndpoints() ? "http" : "https";

// Services
var identityApi = builder.AddProject<Projects.Identity_API>("identity-api", launchProfileName)
    .WithExternalHttpEndpoints()
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(identityDb)
    .WithHttpHealthCheck("/health");

var identityEndpoint = identityApi.GetEndpoint(launchProfileName);

var customerApi = builder.AddProject<Projects.Customer_API>("customer-api")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(customerDb)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

var mediaApi = builder.AddProject<Projects.Media_API>("media-api")
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

var catalogApi = builder.AddProject<Projects.Catalog_API>("catalog-api")
    .WithHttpEndpoint(port: 5232, targetPort: 5232, name: "grpc", isProxied: false)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(catalogDb)
    .WithReference(redis);

catalogApi
    .WithEnvironment("Kestrel__Endpoints__http__Url",
        ReferenceExpression.Create($"http://localhost:{catalogApi.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5232")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

var basketApi = builder.AddProject<Projects.Basket_API>("basket-api")
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(catalogApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithEnvironment("Identity__Url", identityEndpoint);

var orderingApi = builder.AddProject<Projects.Ordering_API>("ordering-api")
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(orderDb).WaitFor(orderDb)
    .WithReference(catalogApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

builder.AddProject<Projects.OrderProcessor>("order-processor")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(orderDb)
    .WaitFor(orderingApi); // wait for the orderingApi to be ready because that contains the EF migrations

builder.AddProject<Projects.PaymentProcessor>("payment-processor")
    .WithReference(rabbitMq).WaitFor(rabbitMq);

var webHooksApi = builder.AddProject<Projects.Webhooks_API>("webhooks-api")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(webhooksDb)
    .WithEnvironment("Identity__Url", identityEndpoint);

// Apps
var webhooksClient = builder.AddProject<Projects.WebhookClient>("webhooksclient", launchProfileName)
    .WithReference(webHooksApi)
    .WithEnvironment("IdentityUrl", identityEndpoint);

// AI Service (FastAPI / PydanticAI Chatbot)
var aiServiceDir = Path.Combine(builder.AppHostDirectory, "../AIService");
var venvPython = Path.Combine(aiServiceDir, ".venv", OperatingSystem.IsWindows() ? "Scripts/python.exe" : "bin/python");
var pythonExecutable = File.Exists(venvPython) ? venvPython : "python";

var aiService = builder.AddExecutable("ai-service", pythonExecutable, "../AIService", "-m", "uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000")
    .WithHttpEndpoint(port: 8000, targetPort: 8000, name: "http", isProxied: false)
    .WithExternalHttpEndpoints()
    .WithReference(catalogApi)
    .WithEnvironment("CATALOG_API_BASE_URL", catalogApi.GetEndpoint("http"));

// API Gateway (YARP Reverse Proxy)
var gateway = builder.AddYarp("gateway")
    .WithEndpoint("http", e => e.Port = 5220)
    .WithExternalHttpEndpoints()
    .ConfigureApiGatewayRoutes(catalogApi, basketApi, orderingApi, identityApi, customerApi, mediaApi);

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

webhooksClient.WithEnvironment("CallBackUrl", webhooksClient.GetEndpoint(launchProfileName));

// Identity has a reference to all of the apps for callback urls
identityApi.WithEnvironment("BasketApiClient", basketApi.GetEndpoint("http"))
           .WithEnvironment("OrderingApiClient", orderingApi.GetEndpoint("http"))
           .WithEnvironment("WebhooksApiClient", webHooksApi.GetEndpoint("http"))
           .WithEnvironment("WebhooksWebClient", webhooksClient.GetEndpoint(launchProfileName))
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
