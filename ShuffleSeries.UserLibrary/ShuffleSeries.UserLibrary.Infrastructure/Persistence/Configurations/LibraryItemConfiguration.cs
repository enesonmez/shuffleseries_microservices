using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.UserLibrary.Domain.Entities;

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence.Configurations;

internal sealed class LibraryItemConfiguration : IEntityTypeConfiguration<LibraryItem>
{
    public void Configure(EntityTypeBuilder<LibraryItem> builder)
    {
        builder.ToTable("LibraryItems");
        builder.HasKey(x => x.Id);

        // One row per user and title: a title cannot be added twice or be in both lists
        builder.HasIndex(x => new { x.UserId, x.MediaId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        // Serves a page of one list, newest first
        builder.HasIndex(x => new { x.UserId, x.Status, x.ListedAtUtc })
            .IsDescending(false, false, true);

        builder.HasOne<MediaSnapshot>()
            .WithMany()
            .HasForeignKey(x => x.MediaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
