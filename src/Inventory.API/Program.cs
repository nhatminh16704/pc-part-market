using eShop.Inventory.API.Extensions;
using eShop.Inventory.API.Features.Inventory;
using eShop.Inventory.API.Grpc;
using eShop.ServiceDefaults;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApplicationServices();
builder.Services.AddGrpc();

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference(options => options.DefaultFonts = false);
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapInventoryEndpoints();
app.MapGrpcService<InventoryGrpcService>();

app.Run();

