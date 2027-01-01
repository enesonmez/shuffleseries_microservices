using JasperFx;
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
using ShuffleSeries.UserLibrary.Api.Endpoints;
using ShuffleSeries.UserLibrary.Api.Grpc;
using ShuffleSeries.UserLibrary.Application;
using ShuffleSeries.UserLibrary.Infrastructure;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSharedSerilog("UserLibrary.Api");
builder.Configuration.AddVault("userlibrary");

builder.Host.UseWolverine(opts =>
{
    opts.AddUserLibraryApplicationMessaging();
});
builder.Host.ConfigureServices((context, services) =>
{
    services.ConfigureWolverine(opts =>
    {
        opts.AddUserLibraryMessagingTransport(context.Configuration);
        opts.UseSharedPreGeneratedCode(context);
    });
});

builder.Services.AddSharedCorrelation();
builder.Services.AddSharedOpenTelemetry(builder.Configuration, "UserLibrary.Api");
builder.Services.AddSharedHealthChecks();

builder.Services.AddSharedSwagger(options =>
{
    options.Title = "ShuffleSeries User Library API";
    options.Version = "v1";
    options.Description = "User Library Bounded Context - Watchlist and watched titles";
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
    await app.ApplyDatabaseMigrationsAsync<UserLibraryDbContext>(
        (context, _) => UserLibraryDbSeeder.SeedAsync(context));
}

app.MapLibraryEndpoints();
app.MapGrpcService<LibraryGrpcService>().RequireAuthorization();

// JasperFx command line: plain start runs the host, "codegen write" regenerates Internal/Generated
return await app.RunJasperFxCommands(args);

#pragma warning disable ASP0027
public partial class Program
{
    protected Program() { }
}
#pragma warning restore ASP0027
