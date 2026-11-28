using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    "ocelot.json",
    optional: false,
    reloadOnChange: false);

builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer(options =>
    {
        options.MetadataAddress = "http://keycloak:8080/realms/order-project/.well-known/openid-configuration";
        options.TokenValidationParameters.ValidIssuer = "http://localhost:8180/realms/order-project";
        options.Audience = "orders-api";
        options.RequireHttpsMetadata = false;
    });
builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();

await app.UseOcelot();

await app.RunAsync();
