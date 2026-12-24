using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Models;

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence.Configurations;

internal sealed class MediaSnapshotConfiguration : IEntityTypeConfiguration<MediaSnapshot>
{
    public void Configure(EntityTypeBuilder<MediaSnapshot> builder)
    {
        builder.ToTable("MediaSnapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Only ever read as a whole, so it needs no columns of its own
        builder.Property(x => x.Details)
            .HasColumnType("jsonb")
            .HasConversion(
                details => JsonSerializer.Serialize(details, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<MediaDetails>(json, JsonSerializerOptions.Default)!);

        // Two updates of one title can run at the same time; the slower one must not write its older data
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(x => x.SeriesId)
            .HasFilter("\"SeriesId\" IS NOT NULL");
    }
}
