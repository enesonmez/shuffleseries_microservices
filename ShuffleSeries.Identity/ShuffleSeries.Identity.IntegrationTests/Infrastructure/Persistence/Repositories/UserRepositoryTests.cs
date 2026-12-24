using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Infrastructure.Persistence.Repositories;

namespace ShuffleSeries.Identity.IntegrationTests.Infrastructure.Persistence.Repositories;

public class UserRepositoryTests(IdentityApiFactory factory) : IdentityIntegrationTestBase(factory)
{
    [Fact]
    public async Task UpgradePasswordHashAsync_WhenPasswordChangedMeanwhile_ShouldKeepTheNewPassword()
    {
        // Arrange: giriş "old_hash" okudu, ardından parola değişti
        await using var context = Factory.CreateDbContext();
        var user = User.CreateStandard("rehash.race@shuffleseries.com", "hash_of_new_password");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var sut = new UserRepository(context, TimeProvider.System);
        Task<string?> ReadHashAsync() => context.Users.Where(u => u.Id == user.Id).Select(u => u.PasswordHash).SingleAsync();

        // Act & Assert
        await sut.UpgradePasswordHashAsync(user.Id, "old_hash", "stronger_hash_of_old_password");
        (await ReadHashAsync()).Should().Be("hash_of_new_password");

        await sut.UpgradePasswordHashAsync(user.Id, "hash_of_new_password", "stronger_hash_of_new_password");
        (await ReadHashAsync()).Should().Be("stronger_hash_of_new_password");
    }
}
