using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Persistence;

public class MediaSnapshotConcurrencyTests(UserLibraryApiFactory factory) : UserLibraryIntegrationTestBase(factory)
{
    [Fact]
    public async Task SlowerOfTwoUpdates_ShouldFail_InsteadOfWritingItsOlderData()
    {
        var movie = Catalog.AddMovie("Old");
        await SaveAsync(Client, "watchlist", movie);
        using var slowScope = Factory.Services.CreateScope();
        var slowContext = slowScope.ServiceProvider.GetRequiredService<UserLibraryDbContext>();
        var slowCopy = await slowContext.MediaSnapshots.SingleAsync();
        var olderDetails = (await FindAsync(movie)).Details;

        Catalog.Rename(movie, "New");
        await QueryDbAsync(async db =>
        {
            (await db.MediaSnapshots.SingleAsync()).Refresh((await FindAsync(movie)).Details);
            return await db.SaveChangesAsync();
        });
        slowCopy.Refresh(olderDetails);
        var act = () => slowContext.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await QueryDbAsync(db => db.MediaSnapshots.SingleAsync())).Details.Titles["en"].Should().Be("New");
    }

    private async Task<MediaSnapshot> FindAsync(Guid id) => (await Catalog.FindAsync(id))!;
}
