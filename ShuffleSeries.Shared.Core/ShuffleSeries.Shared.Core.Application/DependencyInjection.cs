using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Application.Middlewares;
using Wolverine;
using Wolverine.FluentValidation;

namespace ShuffleSeries.Shared.Core.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Extension method for configuring Shared.Core.Application services.
    /// </summary>
    public static IServiceCollection AddSharedApplication(this IServiceCollection services) => services;

    /// <summary>
    /// The handler pipeline of every service: finds the handlers in <paramref name="applicationAssembly"/>, validates
    /// requests before they run, and logs them.
    /// </summary>
    public static void UseSharedApplicationMessaging(this WolverineOptions opts, Assembly applicationAssembly)
    {
        opts.UseFluentValidation();
        opts.Discovery.IncludeAssembly(applicationAssembly);
        opts.RestoreV5Defaults();
        opts.Policies.AddMiddleware(typeof(PerformanceMiddleware));
        opts.Policies.AddMiddleware(typeof(LoggingMiddleware));
    }
}
