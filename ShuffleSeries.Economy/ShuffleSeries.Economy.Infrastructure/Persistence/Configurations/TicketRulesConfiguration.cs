using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Configurations;

internal sealed class TicketRulesConfiguration : IEntityTypeConfiguration<TicketRules>
{
    public void Configure(EntityTypeBuilder<TicketRules> builder)
    {
        // Until there is a back office, new rules are inserted with SQL, so the database checks them itself
        builder.ToTable("TicketRules", table => table.HasCheckConstraint(
            "CK_TicketRules_Limits",
            """
            "GuestTickets" BETWEEN 0 AND 1000 AND "HoneymoonDays" BETWEEN 0 AND 365 AND "DailyTickets" BETWEEN 0 AND 1000
            AND "RatingsPerReward" BETWEEN 1 AND 1000 AND "TicketsPerReward" BETWEEN 0 AND 1000 AND "MaxRatingTicketsPerDay" BETWEEN 0 AND 1000
            AND "TicketsPerReward" <= "MaxRatingTicketsPerDay"
            """));
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.EffectiveFromUtc).IsUnique();

        // Part of the migration and not of the seeder: the service cannot work without rules, and the seeder runs only in Development
        builder.HasData(new
        {
            Id = new Guid("0197f0a0-0000-7000-8000-000000000001"),
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            GuestTickets = 3,
            HoneymoonDays = 14,
            DailyTickets = 15,
            RatingsPerReward = 3,
            TicketsPerReward = 3,
            MaxRatingTicketsPerDay = 9,
            CreatedAtUtc = new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc),
            CreatedBy = "initial-migration",
            IsDeleted = false
        });
    }
}
