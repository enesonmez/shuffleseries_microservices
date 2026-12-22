namespace ShuffleSeries.Identity.Application.Common.Interfaces;

/// <summary>
/// Hesap bazlı kaba kuvvet (brute-force) koruması: IP'den bağımsız olarak e-posta başına başarısız giriş sayacı tutar.
/// </summary>
public interface ILoginAttemptLimiter
{
    Task<bool> IsLockedAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task RegisterFailureAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task ResetAsync(string normalizedEmail, CancellationToken cancellationToken);
}
