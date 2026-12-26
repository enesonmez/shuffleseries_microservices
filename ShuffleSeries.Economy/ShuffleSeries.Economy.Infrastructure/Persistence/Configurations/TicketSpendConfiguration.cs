using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Configurations;

internal sealed class TicketSpendConfiguration : IEntityTypeConfiguration<TicketSpend>
{
    public void Configure(EntityTypeBuilder<TicketSpend> builder)
    {
        builder.ToTable("TicketSpends");
        builder.HasKey(x => new { x.UserId, x.IdempotencyKey });

        builder.HasOne<TicketWallet>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
