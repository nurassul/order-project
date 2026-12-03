using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "ApiGateway";

builder.Services.AddSerilog((_, logger) => logger
    .Enrich.FromLogContext()
    .Enrich.WithProperty("ServiceName", serviceName)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(serviceName))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource(serviceName)
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri("http://jaeger:4317");
        }));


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
        options.MapInboundClaims = false;
    });
builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();
app.UseSerilogRequestLogging();

app.Use(async (context, next) =>
{
    context.Request.Headers.Remove("X-User-Id");
    await next(context);
});

await app.UseOcelot();

await app.RunAsync();
