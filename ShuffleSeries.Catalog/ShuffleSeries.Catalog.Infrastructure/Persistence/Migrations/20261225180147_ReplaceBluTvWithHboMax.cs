using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceBluTvWithHboMax : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // BluTV became HBO Max in Türkiye. The row is updated in place: titles, cards and library entries point to its Id.
            migrationBuilder.Sql("""
                UPDATE "Platforms"
                SET "Name" = 'HBO Max',
                    "Slug" = 'hbo-max',
                    "LogoUrl" = 'https://assets.shuffleseries.com/platforms/hbo-max.svg',
                    "InactiveLogoUrl" = 'https://assets.shuffleseries.com/platforms/hbo-max-inactive.svg',
                    "BaseWebUrl" = 'https://www.hbomax.com/tr/tr',
                    "BaseAppSchemeUrl" = NULL,
                    "ModifiedAtUtc" = now()
                WHERE "Slug" = 'blutv'
                  AND NOT EXISTS (SELECT 1 FROM "Platforms" WHERE "Slug" = 'hbo-max' AND "IsDeleted" = false);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Platforms"
                SET "Name" = 'BluTV',
                    "Slug" = 'blutv',
                    "LogoUrl" = 'https://assets.shuffleseries.com/platforms/blutv.svg',
                    "InactiveLogoUrl" = 'https://assets.shuffleseries.com/platforms/blutv-inactive.svg',
                    "BaseWebUrl" = 'https://www.blutv.com',
                    "BaseAppSchemeUrl" = 'blutv://',
                    "ModifiedAtUtc" = now()
                WHERE "Slug" = 'hbo-max'
                  AND NOT EXISTS (SELECT 1 FROM "Platforms" WHERE "Slug" = 'blutv' AND "IsDeleted" = false);
                """);
        }
    }
}
