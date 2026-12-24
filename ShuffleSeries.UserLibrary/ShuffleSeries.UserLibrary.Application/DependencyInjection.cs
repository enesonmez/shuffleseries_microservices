using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Application;
using ShuffleSeries.Shared.Core.Application.Middlewares;
using ShuffleSeries.UserLibrary.Application.Common.Services;
using Wolverine;
using Wolverine.FluentValidation;

namespace ShuffleSeries.UserLibrary.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddSharedApplication();
        services.AddValidatorsFromAssembly(assembly);
        services.AddScoped<MediaSnapshotRefresher>();

        return services;
    }

    public static void AddUserLibraryApplicationMessaging(this WolverineOptions opts)
    {
        opts.UseFluentValidation();
        opts.Discovery.IncludeAssembly(typeof(DependencyInjection).Assembly);
        opts.RestoreV5Defaults();
        opts.Policies.AddMiddleware(typeof(PerformanceMiddleware));
        opts.Policies.AddMiddleware(typeof(LoggingMiddleware));
    }
}
