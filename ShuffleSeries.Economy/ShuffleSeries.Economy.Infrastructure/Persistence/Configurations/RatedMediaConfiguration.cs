using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Configurations;

internal sealed class RatedMediaConfiguration : IEntityTypeConfiguration<RatedMedia>
{
    public void Configure(EntityTypeBuilder<RatedMedia> builder)
    {
        builder.ToTable("RatedMedia");
        builder.HasKey(x => new { x.UserId, x.MediaId });

        // A rating that is being saved while the account is deleted fails on this key instead of leaving personal data behind
        builder.HasOne<TicketWallet>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
