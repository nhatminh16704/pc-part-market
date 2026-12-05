using eShop.Identity.API.Features.Rbac;
using eShop.Identity.API.Grpc;
using eShop.BuildingBlocks.Web.Rbac;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddNpgsqlDbContext<ApplicationDbContext>("identitydb");

// Apply database migration automatically.
builder.Services.AddMigration<ApplicationDbContext, UsersSeed>();

builder.AddMassTransitEventBus("eventbus", x =>
{
    x.AddEntityFrameworkOutbox<ApplicationDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<RsaKeyManager>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

// Validate Bearer tokens issued by this service itself (used by /api/auth/me)
builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<RsaKeyManager>((options, rsaKeyManager) =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = rsaKeyManager.GetSigningKey()
        };
    });
builder.Services.AddAuthorization();

builder.AddRbacAuthorization(registerGrpcSource: false);
builder.Services.AddScoped<IRbacRolePermissionSource, DbRbacRolePermissionSource>();

builder.Services.AddGrpc();

builder.Services.AddOpenApi();

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference(options => options.DefaultFonts = false);
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();
}

// Cookie policy for compatibility
app.UseCookiePolicy(new CookiePolicyOptions { MinimumSameSitePolicy = SameSiteMode.Lax });
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Map OpenID Discovery & JWKS endpoints
app.MapDiscoveryEndpoints();

// Map REST Auth Minimal APIs (/api/auth/login, /api/auth/register, /api/auth/me)
app.MapAuthEndpoints();
app.MapRbacEndpoints();

app.MapGrpcService<eShop.Identity.API.Grpc.IdentityUsersService>();
app.MapGrpcService<RbacGrpcService>();

app.Run();
