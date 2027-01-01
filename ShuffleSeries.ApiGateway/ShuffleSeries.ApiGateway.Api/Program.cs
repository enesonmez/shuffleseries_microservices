using ShuffleSeries.ApiGateway.Api.Extensions;
using ShuffleSeries.ApiGateway.Api.Middlewares;
using ShuffleSeries.ApiGateway.Api.RateLimiting;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Redis;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Vault;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Web;
using ShuffleSeries.Shared.Core.Web.Authentication;
using ShuffleSeries.Shared.Core.Web.Correlation;
using ShuffleSeries.Shared.Core.Web.Cors;
using ShuffleSeries.Shared.Core.Web.ForwardedHeaders;
using ShuffleSeries.Shared.Core.Web.Health;
using ShuffleSeries.Shared.Core.Web.Logging;
using ShuffleSeries.Shared.Core.Web.Observability;
using ShuffleSeries.Shared.Core.Web.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog with extensible sinks (Console, File, PostgreSQL)
builder.Host.UseSharedSerilog("ApiGateway");

// Configure HashiCorp Vault Secrets Management
builder.Configuration.AddVault("apigateway");

// Add Distributed Correlation ID Tracking
builder.Services.AddSharedCorrelation();

// Add OpenTelemetry Tracing and Metrics
builder.Services.AddSharedOpenTelemetry(builder.Configuration, "ApiGateway");

// Add Health Checks
builder.Services.AddSharedHealthChecks();

// Add Centralized CORS Policy
builder.Services.AddSharedCors(builder.Configuration);

// Add Redis Connection, Health Check & Token Blacklist
builder.Services.AddSharedRedis(builder.Configuration);
builder.Services.AddSharedRedisHealthCheck();
builder.Services.AddSharedTokenBlacklist();

// Add JWT Authentication & Authorization Policies
builder.Services.AddSharedJwtAuthentication(builder.Configuration);

// Add Global & Strict Rate Limiters
builder.Services.AddSharedRateLimiter();
builder.Services.AddCardDrawLimiter();

// Add Standard RFC 7807 Global Exception Handling
builder.Services.AddSharedExceptionHandling();

builder.Services.AddSharedForwardedHeaders(builder.Configuration);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseForwardedHeaders();

app.UseSharedCorrelation();

app.UseSharedExceptionHandling();

app.UseSharedCors();

app.MapSharedHealthChecks();

app.UseAuthentication();

app.UseTokenRevocationGuard();

app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "ShuffleSeries API Gateway - Aggregated Documentation";

        // Mikroservislerin OpenAPI v3 spesifikasyonları Gateway dropdown'ına eklenir:
        options.SwaggerEndpoint("/catalog-api/openapi/v1.json", "Catalog Service API (v1)");
        options.SwaggerEndpoint("/identity-api/openapi/v1.json", "Identity Service API (v1)");
        options.SwaggerEndpoint("/shuffle-api/openapi/v1.json", "Shuffle Engine API (v1)");
        options.SwaggerEndpoint("/library-api/openapi/v1.json", "User Library API (v1)");
        options.SwaggerEndpoint("/economy-api/openapi/v1.json", "Economy API (v1)");
    });
}

app.MapGatewayReverseProxy();

await app.RunAsync();

#pragma warning disable ASP0027 // Required for WebApplicationFactory<Program> in public integration test fixtures
public partial class Program { protected Program() { } }
#pragma warning restore ASP0027
