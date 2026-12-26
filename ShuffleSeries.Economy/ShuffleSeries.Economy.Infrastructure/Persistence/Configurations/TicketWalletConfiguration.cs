using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Configurations;

internal sealed class TicketWalletConfiguration : IEntityTypeConfiguration<TicketWallet>
{
    public void Configure(EntityTypeBuilder<TicketWallet> builder)
    {
        // The last line of defence: no bug in the code can take a ticket that is not there
        builder.ToTable("TicketWallets", table => table.HasCheckConstraint(
            "CK_TicketWallets_NotNegative",
            "\"QuotaRemaining\" >= 0 AND \"EarnedTickets\" >= 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Two requests of one user can run at the same time; the slower one must not write an older balance
        builder.Property<uint>("xmin").IsRowVersion();
    }
}
