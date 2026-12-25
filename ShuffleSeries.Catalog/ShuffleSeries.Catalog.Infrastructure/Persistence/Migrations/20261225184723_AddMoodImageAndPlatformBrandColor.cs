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

            // Platforms added by hand keep no color; clients show a neutral one.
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
