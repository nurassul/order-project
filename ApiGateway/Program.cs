using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "ApiGateway";

var metadataAddress = builder.Configuration["METADATA_ADDRESS_KEYCLOAK"] ??
                      throw new InvalidOperationException("Не задан METADATA_ADDRESS_KEYCLOAK");

var validIssuer = builder.Configuration["VALID_ISSUER"] ??
                  throw new InvalidOperationException("Не задан VALID_ISSUER");

var otelExporter = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ??
                   throw new InvalidOperationException("Не задан OTEL_EXPORTER_OTLP_ENDPOINT");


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
            options.Endpoint = new Uri(otelExporter);
        }));


builder.Configuration.AddJsonFile(
    "ocelot.json",
    optional: false,
    reloadOnChange: false);

builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer(options =>
    {
        options.MetadataAddress = metadataAddress;
        options.TokenValidationParameters.ValidIssuer = validIssuer;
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
