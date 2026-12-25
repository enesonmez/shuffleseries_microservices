using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceMindBendingMoodText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The old wording could raise the age rating in the app stores. Texts edited by hand stay as they are.
            migrationBuilder.Sql("""
                UPDATE "MoodTranslations"
                SET "Description" = replace("Description",
                        'zaman yolculuğu veya mind-fuck yapımlar.', 'zaman yolculuklu ve ters köşe yapan yapımlar.'),
                    "VibeTags" = replace("VibeTags", 'Mind-Fuck',
                        CASE "LanguageCode" WHEN 'tr' THEN 'Ters Köşe' ELSE 'Plot Twist' END)
                WHERE "MoodId" IN (SELECT "Id" FROM "Moods" WHERE "Code" = 'beyin-yakanlar');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old wording is not worth restoring.
        }
    }
}
