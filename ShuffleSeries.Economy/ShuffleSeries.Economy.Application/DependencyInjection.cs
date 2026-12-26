using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Economy.Application.Common.Services;
using ShuffleSeries.Shared.Core.Application;
using Wolverine;

namespace ShuffleSeries.Economy.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddSharedApplication();
        services.AddValidatorsFromAssembly(assembly);
        services.AddScoped<TicketWalletProvider>();

        return services;
    }

    public static void AddEconomyApplicationMessaging(this WolverineOptions opts) =>
        opts.UseSharedApplicationMessaging(typeof(DependencyInjection).Assembly);
}
