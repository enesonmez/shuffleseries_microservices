using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Shared.Core.Domain.Inbox;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure.Extensions;
using ShuffleSeries.Shared.Core.Infrastructure.Persistence.Configurations;
using ShuffleSeries.UserLibrary.Domain.Entities;

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence;

public sealed class UserLibraryDbContext(DbContextOptions<UserLibraryDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<LibraryItem> LibraryItems => Set<LibraryItem>();

    public DbSet<MediaSnapshot> MediaSnapshots => Set<MediaSnapshot>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserLibraryDbContext).Assembly);
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplySoftDeleteQueryFilters();
        base.OnModelCreating(modelBuilder);
    }
}
