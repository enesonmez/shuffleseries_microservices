using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShuffleSeries.Economy.Domain.Repositories;
using ShuffleSeries.Economy.Infrastructure.Persistence;
using ShuffleSeries.Economy.Infrastructure.Persistence.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.HealthChecks;
using Wolverine.RabbitMQ;

namespace ShuffleSeries.Economy.Infrastructure;

public static class DependencyInjection
{
    public const string InboundQueueName = "shuffleseries.economy.events";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSharedInfrastructure();

        services.AddSharedDbContext<EconomyDbContext>(configuration);
        services.AddSharedInbox<EconomyDbContext>();
        services.AddMemoryCache();
        services.AddScoped<ITicketWalletRepository, TicketWalletRepository>();
        services.AddScoped<ITicketRulesRepository, TicketRulesRepository>();

        services.AddSharedRabbitMqHealthCheck(configuration);
        services.AddHealthChecks()
            .AddWolverine(tags: ["messaging", "wolverine", "ready"]);

        return services;
    }

    public static void AddEconomyMessagingTransport(this WolverineOptions opts, IConfiguration configuration)
    {
        opts.UseSharedRabbitMq(configuration, "shuffleseries.economy");

        opts.Policies.Add(new IntegrationEventFailurePolicy(ex => ex is NpgsqlException { IsTransient: true }));

        // Requests of one user met on the same wallet: the losers run again in a new scope and see the new balance.
        // Five times, because a phone can report the five cards of its deck at once and the last one loses four races.
        opts.Policies.OnException<DbUpdateException>()
            .RetryTimes(5);

        opts.ListenToRabbitQueue(InboundQueueName, queue =>
            {
                queue.BindExchange("shuffleseries.identity");
                queue.BindExchange("shuffleseries.userlibrary");
            })
            .PreFetchCount(32);
    }
}
