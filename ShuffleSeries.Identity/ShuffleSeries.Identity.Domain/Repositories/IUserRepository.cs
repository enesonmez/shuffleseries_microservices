using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Identity.Domain.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailWithLoginsAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken cancellationToken = default);
    Task<User?> GetByLoginAsync(string provider, string providerKey, CancellationToken cancellationToken = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Aynı parolanın daha güçlü hash'ini yazar; oturumlar ve SecurityStamp değişmez.
    /// Hash bu arada değiştiyse (parola değişikliği, hesap silme) hiçbir şey yazmaz.
    /// </summary>
    Task UpgradePasswordHashAsync(Guid userId, string currentHash, string upgradedHash, CancellationToken cancellationToken = default);

    Task ScrubRefreshTokenIpsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
