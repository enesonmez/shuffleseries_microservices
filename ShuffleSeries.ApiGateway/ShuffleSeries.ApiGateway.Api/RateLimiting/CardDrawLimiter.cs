using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using ShuffleSeries.Shared.Core.Web.Extensions;

namespace ShuffleSeries.ApiGateway.Api.RateLimiting;

/// <summary>
/// Kart çekmek ücretsizdir; bu sınır bir botun kataloğu kısa sürede kopyalamasını önler. Bilet kaçağını durdurmaz.
/// Kova 30 istek alır ve 2 saniyede 1 dolar: kullanıcı başına sürekli hız dakikada 30 istektir.
/// </summary>
public static class CardDrawLimiter
{
    /// <summary>appsettings.json içindeki <c>shuffle-route</c> bu adı kullanır.</summary>
    public const string PolicyName = "CardDrawLimiter";

    public const int Burst = 30;

    // shortcut: sayaç pod belleğindedir, Gateway N kopya çalışırsa sınır N katına çıkar; o zaman Redis'e taşınır
    public static IServiceCollection AddCardDrawLimiter(this IServiceCollection services) =>
        services.Configure<RateLimiterOptions>(options => options.AddPolicy(PolicyName, context =>
            context.User.TryGetUserId() is { } userId
                ? RateLimitPartition.GetTokenBucketLimiter(userId, _ => new TokenBucketRateLimiterOptions
                {
                    AutoReplenishment = true,
                    TokenLimit = Burst,
                    TokensPerPeriod = 1,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(2),
                    QueueLimit = 0
                })
                : RateLimitPartition.GetNoLimiter(Guid.Empty))); // Token'sız istek 401 alır, genel sınır onu IP ile sayar
}
