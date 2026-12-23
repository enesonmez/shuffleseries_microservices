using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.Redis;
using StackExchange.Redis;

namespace ShuffleSeries.Identity.Infrastructure.Services;

/// <summary>
/// Redis tabanlı sabit pencereli başarısız giriş sayacı. Redis erişilemezse giriş akışı engellenmez (fail-open);
/// IP bazlı StrictLimiter yine devrededir.
/// </summary>
internal sealed class RedisLoginAttemptLimiter : ILoginAttemptLimiter
{
    internal const int MaxFailedAttempts = 10;
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private const string KeyPrefix = "login:fail:";

    // INCR + ilk artışta EXPIRE tek atomik adımda: TTL'siz anahtar kalamaz.
    private const string IncrementScript =
        "local c = redis.call('INCR', KEYS[1]) if c == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end return c";

    private readonly IConnectionMultiplexer _redis;
    private readonly RedisOptions _options;
    private readonly ILogger<RedisLoginAttemptLimiter> _logger;

    public RedisLoginAttemptLimiter(
        IConnectionMultiplexer redis,
        IOptions<RedisOptions> options,
        ILogger<RedisLoginAttemptLimiter> logger)
    {
        _redis = redis;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<bool> IsLockedAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        try
        {
            var value = await _redis.GetDatabase().StringGetAsync(FormatKey(normalizedEmail));
            return value.TryParse(out long failures) && failures >= MaxFailedAttempts;
        }
        catch (RedisException ex)
        {
            _logger.LogWarning(ex, "[LoginAttemptLimiter] Redis unavailable; lockout check skipped (fail-open).");
            return false;
        }
    }

    public async Task RegisterFailureAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        try
        {
            await _redis.GetDatabase().ScriptEvaluateAsync(
                IncrementScript,
                [FormatKey(normalizedEmail)],
                [(long)Window.TotalSeconds]);
        }
        catch (RedisException ex)
        {
            _logger.LogWarning(ex, "[LoginAttemptLimiter] Redis unavailable; failed attempt not counted.");
        }
    }

    public async Task ResetAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        try
        {
            await _redis.GetDatabase().KeyDeleteAsync(FormatKey(normalizedEmail));
        }
        catch (RedisException ex)
        {
            _logger.LogWarning(ex, "[LoginAttemptLimiter] Redis unavailable; counter not reset.");
        }
    }

    // E-posta (kişisel veri) anahtarda açık metin tutulmaz. Hesap araması gibi ToUpperInvariant kullanılır:
    // aksi halde "ſ" ile yazılan e-posta aynı hesaba ayrı bir sayaçla ulaşır.
    private RedisKey FormatKey(string normalizedEmail) =>
        $"{_options.InstanceName}{KeyPrefix}{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail.Trim().ToUpperInvariant())))}";
}
