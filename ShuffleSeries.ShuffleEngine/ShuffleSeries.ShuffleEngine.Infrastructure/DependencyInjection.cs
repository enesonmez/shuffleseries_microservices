using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Quartz;
using ShuffleSeries.Shared.Core.Infrastructure;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Redis;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;
using ShuffleSeries.ShuffleEngine.Infrastructure.Configuration;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Catalog;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Library;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Tickets;
using ShuffleSeries.ShuffleEngine.Infrastructure.Persistence;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using Wolverine;
using Wolverine.HealthChecks;
using Wolverine.RabbitMQ;

namespace ShuffleSeries.ShuffleEngine.Infrastructure;

public static class DependencyInjection
{
    public const string InboundQueueName = "shuffleseries.shuffleengine.events";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSharedInfrastructure();

        services.AddSharedDbContext<ShuffleEngineDbContext>(configuration);
        services.AddSharedInbox<ShuffleEngineDbContext>();

        // Redis In-Memory Pool & User State Stores
        services.AddSharedRedis(configuration);
        services.AddSharedRedisHealthCheck();
        services.AddSingleton<IShufflePoolStore, RedisShufflePoolStore>();
        services.AddSingleton<IUserShuffleStateStore, RedisUserShuffleStateStore>();
        services.AddSingleton<IShuffleCandidateIndex, ShuffleCandidateIndex>();
        services.AddResiliencePipeline(RedisStoreGuard.PipelineName, RedisStoreGuard.Configure);
        services.AddSingleton<IShuffleStoreGuard, RedisStoreGuard>();

        // Internal Catalog gRPC Client (HTTP/2 Cleartext h2c + Microsoft Standard Resilience)
        var catalogGrpcAddress = configuration["CatalogGrpc:Address"] ?? "http://localhost:5012";
        services.AddGrpcClient<CatalogGrpc.CatalogGrpcClient>(options =>
            {
                options.Address = new Uri(catalogGrpcAddress);
                // A page of 100 titles grows with the countries: 3.2 MB at 30, and the default limit is 4 MB
                options.ChannelOptionsActions.Add(channel => channel.MaxReceiveMessageSize = 16 * 1024 * 1024);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                EnableMultipleHttp2Connections = true,
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5)
            })
            .AddStandardResilienceHandler();

        services.AddScoped<ICatalogSyncGrpcClient, CatalogSyncGrpcClient>();
        services.AddScoped<IShuffleCacheWarmingService, ShuffleCacheWarmingService>();

        services.AddUserFacingGrpcClient<LibraryGrpc.LibraryGrpcClient>(configuration, "LibraryGrpc:Address");
        services.AddResiliencePipeline(LibraryClient.PipelineName, LibraryClient.Configure);
        services.AddScoped<ILibraryClient, LibraryClient>();
        services.AddUserFacingGrpcClient<TicketGrpc.TicketGrpcClient>(configuration, "EconomyGrpc:Address");
        services.AddScoped<ITicketClient, TicketClient>();
        services.AddScoped<IShuffleOutbox, ShuffleOutbox>();

        // Autonomous Cold-Start & Self-Healing Cache Warming Quartz Job
        services.AddQuartz(configure =>
        {
            var warmJobKey = new JobKey(nameof(EnsureShuffleCacheWarmJob));

            configure.AddJob<EnsureShuffleCacheWarmJob>(warmJobKey)
                .AddTrigger(trigger =>
                    trigger.ForJob(warmJobKey)
                        .WithIdentity($"{nameof(EnsureShuffleCacheWarmJob)}-Trigger")
                        .StartNow()
                        .WithSimpleSchedule(schedule =>
                            schedule.WithIntervalInMinutes(5)
                                .RepeatForever()));

            var outboxJobKey = new JobKey(nameof(ProcessOutboxMessagesJob));

            configure.AddJob<ProcessOutboxMessagesJob>(outboxJobKey)
                .AddTrigger(trigger =>
                    trigger.ForJob(outboxJobKey)
                        .WithIdentity($"{nameof(ProcessOutboxMessagesJob)}-Trigger")
                        .WithSimpleSchedule(schedule =>
                            schedule.WithIntervalInSeconds(10)
                                .RepeatForever()));
        });

        services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });

        // RabbitMQ Broker & Wolverine Runtime Health Checks
        services.AddSharedRabbitMqHealthCheck(configuration);
        services.AddHealthChecks()
            .AddWolverine(tags: ["messaging", "wolverine", "ready"]);

        return services;
    }

    /// <summary>For calls a user waits for. How long they may take in all is the deadline that the caller sets.</summary>
    private static void AddUserFacingGrpcClient<TClient>(this IServiceCollection services, IConfiguration configuration, string addressKey)
        where TClient : class =>
        services.AddGrpcClient<TClient>(options =>
            {
                options.Address = new Uri(configuration[addressKey]
                    ?? throw new InvalidOperationException($"{addressKey} is missing from configuration."));
            })
            // The default grows to 2 minutes, during which calls fail although the service is back
            .ConfigureChannel(options => options.MaxReconnectBackoff = TimeSpan.FromSeconds(2))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                EnableMultipleHttp2Connections = true,
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5)
            })
            .AddStandardResilienceHandler(options =>
            {
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
                options.Retry.MaxRetryAttempts = 1;
                options.Retry.Delay = TimeSpan.FromMilliseconds(200);
            });

    public static void AddShuffleEngineMessagingTransport(this WolverineOptions opts, IConfiguration configuration)
    {
        opts.UseSharedRabbitMq(configuration, "shuffleseries.shuffleengine");

        opts.Policies.Add(new IntegrationEventFailurePolicy(RedisFailure.Matches));

        // Inbound Event Choreography Subscriptions (Bounded Prefetch = 32 against Consumer OOM)
        opts.ListenToRabbitQueue(InboundQueueName, queue =>
            {
                queue.BindExchange("shuffleseries.catalog");
                queue.BindExchange("shuffleseries.identity");
                queue.BindExchange("shuffleseries.subscriptions");
                queue.BindExchange("shuffleseries.userlibrary");
            })
            .PreFetchCount(32);
    }
}
