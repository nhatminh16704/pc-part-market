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
    .WithArgs(
        "-c", "shared_preload_libraries=pg_search",
        "-c", "wal_level=logical",
        "-c", "max_replication_slots=10",
        "-c", "max_wal_senders=10")
    .WithEndpoint("tcp", e => e.Port = 5433)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume();

var elasticsearch = builder.AddContainer("elasticsearch", "docker.elastic.co/elasticsearch/elasticsearch", "8.17.3")
    .WithHttpEndpoint(port: 9200, targetPort: 9200, name: "http")
    .WithEnvironment("discovery.type", "single-node")
    .WithEnvironment("xpack.security.enabled", "false")
    .WithEnvironment("ES_JAVA_OPTS", "-Xms512m -Xmx512m")
    .WithVolume("eshop-elasticsearch-data", "/usr/share/elasticsearch/data")
    .WithLifetime(ContainerLifetime.Persistent);

var kafka = builder.AddContainer("kafka", "apache/kafka", "3.9.0")
    .WithEndpoint(port: 9094, targetPort: 9094, name: "external")
    .WithEndpoint(targetPort: 9092, name: "internal")
    .WithEnvironment("KAFKA_NODE_ID", "1")
    .WithEnvironment("KAFKA_PROCESS_ROLES", "broker,controller")
    .WithEnvironment("KAFKA_LISTENERS", "PLAINTEXT://0.0.0.0:9092,CONTROLLER://localhost:9093,EXTERNAL://0.0.0.0:9094")
    .WithEnvironment("KAFKA_ADVERTISED_LISTENERS", "PLAINTEXT://kafka:9092,EXTERNAL://localhost:9094")
    .WithEnvironment("KAFKA_LISTENER_SECURITY_PROTOCOL_MAP", "CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT,EXTERNAL:PLAINTEXT")
    .WithEnvironment("KAFKA_CONTROLLER_QUORUM_VOTERS", "1@localhost:9093")
    .WithEnvironment("KAFKA_CONTROLLER_LISTENER_NAMES", "CONTROLLER")
    .WithEnvironment("KAFKA_INTER_BROKER_LISTENER_NAME", "PLAINTEXT")
    .WithEnvironment("KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR", "1")
    .WithEnvironment("KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR", "1")
    .WithEnvironment("KAFKA_TRANSACTION_STATE_LOG_MIN_ISR", "1")
    .WithEnvironment("KAFKA_GROUP_INITIAL_REBALANCE_DELAY_MS", "0")
    .WithLifetime(ContainerLifetime.Persistent);

var debezium = builder.AddContainer("debezium", "quay.io/debezium/connect", "3.7.0.Final")
    .WithHttpEndpoint(port: 8083, targetPort: 8083, name: "http")
    .WithEnvironment("BOOTSTRAP_SERVERS", "kafka:9092")
    .WithEnvironment("GROUP_ID", "1")
    .WithEnvironment("CONFIG_STORAGE_TOPIC", "debezium_configs")
    .WithEnvironment("OFFSET_STORAGE_TOPIC", "debezium_offsets")
    .WithEnvironment("STATUS_STORAGE_TOPIC", "debezium_statuses")
    .WithEnvironment("CONFIG_STORAGE_REPLICATION_FACTOR", "1")
    .WithEnvironment("OFFSET_STORAGE_REPLICATION_FACTOR", "1")
    .WithEnvironment("STATUS_STORAGE_REPLICATION_FACTOR", "1")
    .WaitFor(kafka)
    .WaitFor(postgres)
    .WithLifetime(ContainerLifetime.Persistent);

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
    .WithHttpEndpoint(port: 5259, targetPort: 5259, name: "grpc", isProxied: false)
    .WithEndpoint("http", e => e.IsProxied = false)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(inventoryDb).WaitFor(inventoryDb)
    .WithReference(redis)
    .WithReference(catalogApi).WaitFor(catalogApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

inventoryApi
    .WithEnvironment("Kestrel__Endpoints__http__Url",
        ReferenceExpression.Create($"http://localhost:{inventoryApi.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5259")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

var basketApi = builder.AddProject<Projects.Basket_API>("basket-api")
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(catalogApi)
    .WithReference(inventoryApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithEnvironment("Identity__Url", identityEndpoint);

var orderingApi = builder.AddProject<Projects.Ordering_API>("ordering-api")
    .WithHttpEndpoint(port: 5258, targetPort: 5258, name: "grpc", isProxied: false)
    .WithReference(redis)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(orderDb).WaitFor(orderDb)
    .WithReference(catalogApi)
    .WithReference(inventoryApi)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"));

orderingApi
    .WithEnvironment("Kestrel__Endpoints__http__Url",
        ReferenceExpression.Create($"http://localhost:{orderingApi.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5258")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

var paymentApi = builder.AddProject<Projects.Payment_API>("payment-api")
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(paymentDb).WaitFor(paymentDb)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Identity__Url", identityEndpoint);

var searchApi = builder.AddProject<Projects.Search_API>("search-api")
    .WithHttpEndpoint(port: 5257, targetPort: 5257, name: "grpc", isProxied: false)
    .WithReference(catalogApi).WaitFor(catalogApi)
    .WithReference(redis)
    .WithEnvironment("Catalog__GrpcUrl", catalogApi.GetEndpoint("grpc"))
    .WithEnvironment("Inventory__GrpcUrl", inventoryApi.GetEndpoint("grpc"))
    .WithEnvironment("Elasticsearch__Url", elasticsearch.GetEndpoint("http"))
    .WithEnvironment("Kafka__BootstrapServers", "localhost:9094")
    .WithEnvironment("Debezium__Url", debezium.GetEndpoint("http"))
    .WithEnvironment("Debezium__PostgresPassword", postgres.Resource.PasswordParameter)
    .WithEnvironment("Identity__Url", identityEndpoint)
    .WithEnvironment("Identity__GrpcUrl", identityApi.GetEndpoint("grpc"))
    .WithHttpHealthCheck("/health")
    .WaitFor(elasticsearch)
    .WaitFor(kafka)
    .WaitFor(debezium);

searchApi
    .WithEnvironment("Kestrel__Endpoints__http__Url",
        ReferenceExpression.Create($"http://localhost:{searchApi.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"))
    .WithEnvironment("Kestrel__Endpoints__grpc__Url", "http://localhost:5257")
    .WithEnvironment("Kestrel__Endpoints__grpc__Protocols", "Http2");

// AI Service (FastAPI / PydanticAI Chatbot)
var aiServiceDir = Path.Combine(builder.AppHostDirectory, "../AIService");
var venvPython = Path.Combine(aiServiceDir, ".venv", OperatingSystem.IsWindows() ? "Scripts/python.exe" : "bin/python");
var pythonExecutable = File.Exists(venvPython) ? venvPython : "python";

var aiService = builder.AddExecutable("ai-service", pythonExecutable, "../AIService", "-m", "uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000")
    .WithHttpEndpoint(port: 8000, targetPort: 8000, name: "http", isProxied: false)
    .WithHttpEndpoint(port: 5250, targetPort: 5250, name: "grpc", isProxied: false)
    .WithExternalHttpEndpoints()
    .WithReference(catalogApi)
    .WithReference(searchApi)
    .WithReference(orderingApi)
    .WithReference(redis)
    .WithEnvironment("CATALOG_GRPC_URL", catalogApi.GetEndpoint("grpc"))
    .WithEnvironment("SEARCH_GRPC_URL", searchApi.GetEndpoint("grpc"))
    .WithEnvironment("ORDERING_GRPC_URL", orderingApi.GetEndpoint("grpc"))
    .WithEnvironment("REDIS_URL", redis.Resource.ConnectionStringExpression)
    .WithEnvironment("GRPC_PORT", "5250");

searchApi.WithEnvironment("AI__GrpcUrl", aiService.GetEndpoint("grpc"));

// API Gateway (YARP Reverse Proxy)
var gateway = builder.AddYarp("gateway")
    .WithEndpoint("http", e => e.Port = 5220)
    .WithExternalHttpEndpoints()
    .ConfigureApiGatewayRoutes(catalogApi, inventoryApi, basketApi, orderingApi, identityApi, customerApi, mediaApi, paymentApi, searchApi);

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
