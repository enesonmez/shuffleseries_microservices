using JasperFx;
using ShuffleSeries.Identity.Api.Endpoints;
using ShuffleSeries.Identity.Api.RateLimiting;
using ShuffleSeries.Identity.Application;
using ShuffleSeries.Identity.Infrastructure;
using ShuffleSeries.Identity.Infrastructure.Persistence;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Vault;
using ShuffleSeries.Shared.Core.Infrastructure.Extensions;
using ShuffleSeries.Shared.Core.Web;
using ShuffleSeries.Shared.Core.Web.Authentication;
using ShuffleSeries.Shared.Core.Web.Correlation;
using ShuffleSeries.Shared.Core.Web.Cors;
using ShuffleSeries.Shared.Core.Web.ForwardedHeaders;
using ShuffleSeries.Shared.Core.Web.Health;
using ShuffleSeries.Shared.Core.Web.Logging;
using ShuffleSeries.Shared.Core.Web.Messaging;
using ShuffleSeries.Shared.Core.Web.Observability;
using ShuffleSeries.Shared.Core.Web.Swagger;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog with extensible sinks (Console, File, PostgreSQL)
builder.Host.UseSharedSerilog("Identity.Api");

// Configure HashiCorp Vault Secrets Management
builder.Configuration.AddVault("identity");

builder.Host.UseWolverine(opts =>
{
    opts.AddIdentityApplicationMessaging();
});
builder.Host.ConfigureServices((context, services) =>
{
    services.ConfigureWolverine(opts =>
    {
        opts.AddIdentityMessagingTransport(context.Configuration);
        opts.UseSharedPreGeneratedCode(context);
    });
});

// Add Distributed Correlation ID Tracking
builder.Services.AddSharedCorrelation();

// Add OpenTelemetry Tracing and Metrics
builder.Services.AddSharedOpenTelemetry(builder.Configuration, "Identity.Api");

// Add Standard Health Checks (Liveness & Readiness)
builder.Services.AddSharedHealthChecks();

// Add Swagger & OpenAPI Documentation
builder.Services.AddSharedSwagger(options =>
{
    options.Title = "ShuffleSeries Identity API";
    options.Version = "v1";
    options.Description = "Identity Bounded Context - Authentication, JWT Token Management, Guest Sessions, and Social Login";
    options.IncludeJwtSecurity = true;
});

// Add Shared JWT Authentication & Authorization (Blacklist validation is performed at API Gateway Edge)
builder.Services.AddSharedJwtAuthentication(builder.Configuration, validateTokenBlacklist: false);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Add Centralized CORS Policy
builder.Services.AddSharedCors(builder.Configuration);

builder.Services.AddSharedExceptionHandling();

builder.Services.AddSharedForwardedHeaders(builder.Configuration);

builder.Services.AddPasswordHashingLimiter();

var app = builder.Build();

app.UseForwardedHeaders();

app.UseSharedCorrelation();

app.UseSharedExceptionHandling();

app.UseSharedCors();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapSharedHealthChecks();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSharedSwagger();
    await app.ApplyDatabaseMigrationsAsync<IdentityDbContext>(
        (context, _) => IdentityDbSeeder.SeedAsync(context));
}

app.MapAuthEndpoints();

// JasperFx command line: plain start runs the host, "codegen write" regenerates Internal/Generated
return await app.RunJasperFxCommands(args);

#pragma warning disable ASP0027 // Required for WebApplicationFactory<Program> in integration test projects
public partial class Program
{
    protected Program()
    {
    }
}
#pragma warning restore ASP0027
