using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCountryToPlatformLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Links stored so far were entered for Türkiye. Without a country they would never be shown.
            migrationBuilder.Sql("""
                UPDATE "MediaSnapshots"
                SET "Details" = jsonb_set("Details", '{Platforms}', (
                    SELECT jsonb_agg('{"CountryCode": "TR"}'::jsonb || link)
                    FROM jsonb_array_elements("Details" -> 'Platforms') AS link))
                WHERE jsonb_array_length("Details" -> 'Platforms') > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Older code would show the links of every country, so only the Turkish ones are kept.
            migrationBuilder.Sql("""
                UPDATE "MediaSnapshots"
                SET "Details" = jsonb_set("Details", '{Platforms}', COALESCE((
                    SELECT jsonb_agg(link - 'CountryCode')
                    FROM jsonb_array_elements("Details" -> 'Platforms') AS link
                    WHERE link ->> 'CountryCode' = 'TR'), '[]'::jsonb));
                """);
        }
    }
}
