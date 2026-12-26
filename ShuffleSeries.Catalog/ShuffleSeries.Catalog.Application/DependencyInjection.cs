using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Application;
using Wolverine;

namespace ShuffleSeries.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddSharedApplication();
        services.AddValidatorsFromAssembly(assembly);

        return services;
    }

    public static void AddCatalogApplicationMessaging(this WolverineOptions opts) =>
        opts.UseSharedApplicationMessaging(typeof(DependencyInjection).Assembly);
}
