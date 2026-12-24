using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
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

    /// <summary>Lets integration event handlers run once per event, using the <c>InboxMessages</c> table of <typeparamref name="TDbContext"/>.</summary>
    public static IServiceCollection AddSharedInbox<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext =>
        services.AddScoped<IInboxIdempotencyService, EfInboxIdempotencyService<TDbContext>>();
}
