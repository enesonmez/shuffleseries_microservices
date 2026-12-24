using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using ShuffleSeries.Shared.Core.Web.RateLimiting;

namespace ShuffleSeries.Identity.Api.RateLimiting;

/// <summary>
/// Parola hash'i hesaplayan endpoint'lere, bütün adresler için ortak eşzamanlılık sınırı.
/// Gateway'in IP başına sınırı çok adresli saldırıyı durdurmaz; bu sınır, saldırıda token yenileme ve misafir girişi
/// gibi diğer isteklere CPU bırakır ve Argon2id'nin belleğini (hash başına 19 MiB) sınırlar.
/// </summary>
public static class PasswordHashingLimiter
{
    public const string PolicyName = "PasswordHashing";

    private const int QueueLimit = 50;

    public static IServiceCollection AddPasswordHashingLimiter(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.OnRejected = RateLimitingExtensions.WriteRejectionAsync;
            options.AddConcurrencyLimiter(PolicyName, limiter =>
            {
                limiter.PermitLimit = Environment.ProcessorCount; // Konteynerde CPU sınırı kadardır
                limiter.QueueLimit = QueueLimit;
                limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            });
        });
}
