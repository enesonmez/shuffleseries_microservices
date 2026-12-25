using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMoodImageAndPlatformBrandColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BrandColorHex",
                table: "Platforms",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "Moods",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            // Rows added by hand keep no color and no image; clients show a neutral color.
            migrationBuilder.Sql("""
                UPDATE "Platforms" AS p
                SET "BrandColorHex" = c.color
                FROM (VALUES
                    ('netflix', '#E50914'),
                    ('prime-video', '#0779FF'),
                    ('disney-plus', '#316777'),
                    ('apple-tv', '#000000'),
                    ('hbo-max', '#000000')) AS c(slug, color)
                WHERE p."Slug" = c.slug;

                UPDATE "Moods"
                SET "ImageUrl" = '/assets/moods/' || "Code" || '-v1.webp'
                WHERE "Code" IN ('kafa-dagitmalik', 'icini-isitanlar', 'beyin-yakanlar', 'zeka-oyunlari', 'gaza-getirenler',
                    'gerim-gerim-gerenler', 'dunyadan-uzaklas', 'gozyasi-garantili', 'ufkunu-genislet');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BrandColorHex",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "Moods");
        }
    }
}
