namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence;

public static class UserLibraryDbSeeder
{
    public static Task SeedAsync(UserLibraryDbContext _, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
