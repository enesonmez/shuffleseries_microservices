using JasperFx;
using ShuffleSeries.Economy.Api.Endpoints;
using ShuffleSeries.Economy.Api.Grpc;
using ShuffleSeries.Economy.Application;
using ShuffleSeries.Economy.Infrastructure;
using ShuffleSeries.Economy.Infrastructure.Persistence;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Vault;
using ShuffleSeries.Shared.Core.Infrastructure.Extensions;
using ShuffleSeries.Shared.Core.Web;
using ShuffleSeries.Shared.Core.Web.Authentication;
using ShuffleSeries.Shared.Core.Web.Correlation;
using ShuffleSeries.Shared.Core.Web.Cors;
using ShuffleSeries.Shared.Core.Web.Health;
using ShuffleSeries.Shared.Core.Web.Localization;
using ShuffleSeries.Shared.Core.Web.Logging;
using ShuffleSeries.Shared.Core.Web.Messaging;
using ShuffleSeries.Shared.Core.Web.Observability;
using ShuffleSeries.Shared.Core.Web.Swagger;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSharedSerilog("Economy.Api");
builder.Configuration.AddVault("economy");

builder.Host.UseWolverine(opts =>
{
    opts.AddEconomyApplicationMessaging();
});
builder.Host.ConfigureServices((context, services) =>
{
    services.ConfigureWolverine(opts =>
    {
        opts.AddEconomyMessagingTransport(context.Configuration);
        opts.UseSharedPreGeneratedCode(context);
    });
});

builder.Services.AddSharedCorrelation();
builder.Services.AddSharedOpenTelemetry(builder.Configuration, "Economy.Api");
builder.Services.AddSharedHealthChecks();

builder.Services.AddSharedSwagger(options =>
{
    options.Title = "ShuffleSeries Economy API";
    options.Version = "v1";
    options.Description = "Economy Bounded Context - Tickets";
    options.IncludeJwtSecurity = true;
});

// Edge (Gateway) enforces Redis token revocation centrally; disable duplicate downstream check
builder.Services.AddSharedJwtAuthentication(builder.Configuration, validateTokenBlacklist: false);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddSharedCors(builder.Configuration);
builder.Services.AddSharedExceptionHandling();
builder.Services.AddSharedLocalization();

builder.Services.AddGrpc();

var app = builder.Build();

app.UseSharedCorrelation();
app.UseSharedExceptionHandling();
app.UseSharedCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapSharedHealthChecks();

if (app.Environment.IsDevelopment())
{
    app.UseSharedSwagger();
    await app.ApplyDatabaseMigrationsAsync<EconomyDbContext>(
        (context, _) => EconomyDbSeeder.SeedAsync(context));
}

app.MapTicketEndpoints();
app.MapGrpcService<TicketGrpcService>().RequireAuthorization();

// JasperFx command line: plain start runs the host, "codegen write" regenerates Internal/Generated
return await app.RunJasperFxCommands(args);

#pragma warning disable ASP0027
public partial class Program
{
    protected Program() { }
}
#pragma warning restore ASP0027
