using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.Catalog.Domain.Entities;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Configurations;

internal sealed class MediaPlatformConfiguration : IEntityTypeConfiguration<MediaPlatform>
{
    public void Configure(EntityTypeBuilder<MediaPlatform> builder)
    {
        builder.ToTable("MediaPlatforms");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.CountryCode)
            .IsRequired()
            .HasMaxLength(CountryCode.Length);

        builder.Property(x => x.WebUrl)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(x => x.AppSchemeUrl)
            .HasMaxLength(500);

        builder.HasIndex(x => new { x.MediaId, x.PlatformId, x.CountryCode })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        // Ters FK indeksi (docs/lessons.md satır 24 kuralı)
        builder.HasIndex(x => x.PlatformId);

        builder.HasOne(x => x.Platform)
            .WithMany()
            .HasForeignKey(x => x.PlatformId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);
    }
}
