namespace ShuffleSeries.Economy.Infrastructure.Persistence;

public static class EconomyDbSeeder
{
    public static async Task SeedAsync(EconomyDbContext context, CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
