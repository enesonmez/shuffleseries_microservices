using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Web.Extensions;
using ShuffleSeries.Shared.Core.Web.Helpers;

namespace ShuffleSeries.Shared.Core.Web.RateLimiting;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddSharedRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = WriteRejectionAsync;

            // Global Limiter: Sistemin genelini kaba kuvvet (brute-force) ve DDoS saldırılarına karşı korur.
            // Kullanıcı login ise kullanıcı bazlı, değilse IP başına saniyede 100 isteğe izin verir.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var userId = context.User.TryGetUserId();
                var partitionKey = userId.HasValue
                    ? $"user:{userId.Value}"
                    : GetIpPartitionKey(context);

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: partitionKey,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = 100, // Saniyede 100 istek
                        QueueLimit = 0,    // Kuyruklama yapma, anında reject et
                        Window = TimeSpan.FromSeconds(1)
                    });
            });

            // Strict Limiter: Giriş, kayıt ve misafir oturumu gibi hassas işlemler için IP başına katı sınır
            // (Guest token minting ile bypass edilmesini önlemek için kullanıcıya göre bölümlenmez).
            // Mobil operatörlerde birçok kullanıcı aynı IP'den çıkar; 20 isteklik kısa yoğunluk geçer, sürekli hız saniyede 5'tir.
            // Dolu bekleyen kova kullanılınca .NET onu bir kez daha doldurur: sessizlikten sonra bir anda en çok 40 istek geçer.
            options.AddPolicy("StrictLimiter", context => RateLimitPartition.GetTokenBucketLimiter(
                partitionKey: GetIpPartitionKey(context),
                factory: _ => new TokenBucketRateLimiterOptions
                {
                    AutoReplenishment = true,
                    TokenLimit = 20,
                    TokensPerPeriod = 5,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                    QueueLimit = 0
                }));
        });

        return services;
    }

    /// <summary>Bütün servislerde aynı 429 ProblemDetails yanıtı (<c>RATE_LIMIT_EXCEEDED</c>).</summary>
    public static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        // Eşzamanlılık sınırı ne zaman yer açılacağını bilemez; o yanıtta başlık olmaz.
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        }

        await ProblemDetailsWriter.WriteAsync(
            context.HttpContext,
            new ProblemDetailsDescriptor(
                StatusCodes.Status429TooManyRequests,
                "Too Many Requests",
                "Rate limit exceeded. Please try again later.",
                "RATE_LIMIT_EXCEEDED",
                "https://tools.ietf.org/html/rfc6585#section-4"),
            cancellationToken);
    }

    // IPv6'da tek bir hat en az /64 blok alır; tam adrese göre sayılırsa istemci adres değiştirerek sınırı aşar.
    private static string GetIpPartitionKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            return "ip:unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return $"ip:{address}";
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return $"ip:{new IPAddress(bytes)}/64";
    }
}
