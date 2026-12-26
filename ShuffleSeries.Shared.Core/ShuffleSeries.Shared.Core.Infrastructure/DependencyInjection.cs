using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Infrastructure.Inbox;
using ShuffleSeries.Shared.Core.Infrastructure.Interceptors;

namespace ShuffleSeries.Shared.Core.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSharedInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<InsertOutboxMessagesInterceptor>();
        services.AddSingleton<SoftDeleteInterceptor>();
        services.AddSingleton<AuditableEntityInterceptor>();
        return services;
    }

    /// <summary>
    /// Registers the PostgreSQL context of a service: pooled, with the audit, soft delete and outbox interceptors, a
    /// readiness check, and as the <see cref="IUnitOfWork"/>. Needs <see cref="AddSharedInfrastructure"/>.
    /// </summary>
    public static IServiceCollection AddSharedDbContext<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configure = null)
        where TDbContext : DbContext, IUnitOfWork
    {
        services.AddDbContextPool<TDbContext>((sp, options) =>
        {
            options.UseNpgsql(configuration.GetConnectionString("Database"))
                .AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<SoftDeleteInterceptor>(),
                    sp.GetRequiredService<InsertOutboxMessagesInterceptor>());
            configure?.Invoke(options);
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<TDbContext>());
        return services.AddSharedDatabaseHealthCheck<TDbContext>();
    }

    /// <summary>Lets integration event handlers run once per event, using the <c>InboxMessages</c> table of <typeparamref name="TDbContext"/>.</summary>
    public static IServiceCollection AddSharedInbox<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext =>
        services.AddScoped<IInboxIdempotencyService, EfInboxIdempotencyService<TDbContext>>();
}
