using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Shared.Core.Domain.Inbox;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure.Extensions;
using ShuffleSeries.Shared.Core.Infrastructure.Persistence.Configurations;

namespace ShuffleSeries.Economy.Infrastructure.Persistence;

public sealed class EconomyDbContext(DbContextOptions<EconomyDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<TicketWallet> TicketWallets => Set<TicketWallet>();

    public DbSet<TicketSpend> TicketSpends => Set<TicketSpend>();

    public DbSet<RatedMedia> RatedMedia => Set<RatedMedia>();

    public DbSet<TicketRules> TicketRules => Set<TicketRules>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EconomyDbContext).Assembly);
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplySoftDeleteQueryFilters();
        base.OnModelCreating(modelBuilder);
    }
}
