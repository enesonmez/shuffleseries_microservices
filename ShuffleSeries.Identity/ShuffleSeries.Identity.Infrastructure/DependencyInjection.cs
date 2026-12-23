using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Identity.Infrastructure.BackgroundJobs;
using ShuffleSeries.Identity.Infrastructure.Configuration;
using ShuffleSeries.Identity.Infrastructure.Persistence;
using ShuffleSeries.Identity.Infrastructure.Persistence.Repositories;
using ShuffleSeries.Identity.Infrastructure.Services;
using ShuffleSeries.Identity.Infrastructure.Services.Social;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Redis;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Infrastructure.Interceptors;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.HealthChecks;
using Wolverine.RabbitMQ;

namespace ShuffleSeries.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddSharedInfrastructure();
        services.AddSharedRedis(configuration);
        services.AddSharedRedisHealthCheck();
        services.AddSharedRabbitMqHealthCheck(configuration);
        services.AddHealthChecks()
            .AddWolverine(tags: ["messaging", "wolverine", "ready"]);
        services.AddSharedTokenBlacklist();

        services.AddDbContextPool<IdentityDbContext>((sp, options) =>
        {
            var auditableInterceptor = sp.GetRequiredService<AuditableEntityInterceptor>();
            var softDeleteInterceptor = sp.GetRequiredService<SoftDeleteInterceptor>();
            var outboxInterceptor = sp.GetRequiredService<InsertOutboxMessagesInterceptor>();

            options.UseNpgsql(configuration.GetConnectionString("Database"))
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning))
                .AddInterceptors(auditableInterceptor, softDeleteInterceptor, outboxInterceptor);
        });

        services.AddSharedDatabaseHealthCheck<IdentityDbContext>();


        // Quartz Background Jobs
        services.AddQuartz(configure =>
        {
            var outboxJobKey = new JobKey(nameof(ProcessOutboxMessagesJob));

            configure.AddJob<ProcessOutboxMessagesJob>(outboxJobKey)
                .AddTrigger(trigger =>
                    trigger.ForJob(outboxJobKey)
                        .WithIdentity($"{nameof(ProcessOutboxMessagesJob)}-Trigger")
                        .WithSimpleSchedule(schedule =>
                            schedule.WithIntervalInSeconds(10)
                                .RepeatForever()));

            var purgeTokensJobKey = new JobKey(nameof(PurgeExpiredRefreshTokensJob));

            configure.AddJob<PurgeExpiredRefreshTokensJob>(purgeTokensJobKey)
                .AddTrigger(trigger =>
                    trigger.ForJob(purgeTokensJobKey)
                        .WithIdentity($"{nameof(PurgeExpiredRefreshTokensJob)}-Trigger")
                        .WithSimpleSchedule(schedule =>
                            schedule.WithIntervalInHours(24)
                                .RepeatForever()));

            var purgeGuestsJobKey = new JobKey(nameof(PurgeAbandonedGuestAccountsJob));

            configure.AddJob<PurgeAbandonedGuestAccountsJob>(purgeGuestsJobKey)
                .AddTrigger(trigger =>
                    trigger.ForJob(purgeGuestsJobKey)
                        .WithIdentity($"{nameof(PurgeAbandonedGuestAccountsJob)}-Trigger")
                        .WithSimpleSchedule(schedule =>
                            schedule.WithIntervalInHours(24)
                                .RepeatForever()));
        });

        services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });

        // Repositories & UnitOfWork
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();

        // Application Services
        services.AddScoped<IPermissionResolver, PermissionResolver>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ILoginAttemptLimiter, RedisLoginAttemptLimiter>();
        services.AddScoped<ITokenService, JwtTokenService>();

        // External Social Auth Providers (Strategy / Provider Pattern)
        services.AddHttpClient();
        services.AddHttpClient("OidcJwks", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
        })
        .AddStandardResilienceHandler();
        services.Configure<ExternalAuthOptions>(configuration.GetSection(ExternalAuthOptions.SectionName));
        services.AddSingleton<ISocialAuthProvider, GoogleAuthProvider>();
        services.AddSingleton<ISocialAuthProvider, AppleAuthProvider>();
        services.AddSingleton<IExternalAuthService, ExternalAuthService>();

        return services;
    }

    public static void AddIdentityMessagingTransport(this WolverineOptions opts, IConfiguration configuration)
    {
        opts.UseRabbitMq(factory => factory.ConfigureFrom(configuration))
            .AutoProvision();

        // Lost race (row version or unique index): run once more on fresh data in a new scope, so the handler
        // answers with the right domain result instead of a 500.
        opts.Policies.OnException<DbUpdateException>()
            .RetryOnce();

        // RabbitMQ Outbound Event Routing (Strictly IIntegrationEvent to prevent internal domain event leakage)
        opts.Publish(rule =>
        {
            rule.MessagesImplementing<IIntegrationEvent>()
                .ToRabbitExchange("shuffleseries.identity");
        });
    }
}
