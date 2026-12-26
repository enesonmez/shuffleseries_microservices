using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Common.Services;
using ShuffleSeries.Shared.Core.Application;
using Wolverine;

namespace ShuffleSeries.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddSharedApplication();
        services.AddValidatorsFromAssembly(assembly);

        services.AddScoped<IAuthResponseService, AuthResponseService>();
        services.AddScoped<IGuestConversionService, GuestConversionService>();

        return services;
    }

    public static void AddIdentityApplicationMessaging(this WolverineOptions opts) =>
        opts.UseSharedApplicationMessaging(typeof(DependencyInjection).Assembly);
}
