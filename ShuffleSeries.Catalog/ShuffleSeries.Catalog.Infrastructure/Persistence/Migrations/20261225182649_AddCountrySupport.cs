using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCountrySupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MediaPlatforms_MediaId_PlatformId",
                table: "MediaPlatforms");

            migrationBuilder.DropIndex(
                name: "IX_EpisodePlatforms_EpisodeId_PlatformId",
                table: "EpisodePlatforms");

            migrationBuilder.AddColumn<string[]>(
                name: "CountryCodes",
                table: "Platforms",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "MediaPlatforms",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "TR");

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "EpisodePlatforms",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "TR");

            // Everything stored so far was entered for Türkiye. The defaults only fill the existing rows.
            migrationBuilder.Sql("""
                ALTER TABLE "MediaPlatforms" ALTER COLUMN "CountryCode" DROP DEFAULT;
                ALTER TABLE "EpisodePlatforms" ALTER COLUMN "CountryCode" DROP DEFAULT;
                ALTER TABLE "Platforms" ALTER COLUMN "CountryCodes" DROP DEFAULT;

                UPDATE "Platforms"
                SET "CountryCodes" = CASE
                    WHEN "Slug" IN ('netflix', 'prime-video', 'disney-plus', 'apple-tv', 'hbo-max')
                        THEN ARRAY['DE', 'GB', 'TR', 'US']
                    ELSE ARRAY['TR']
                END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_MediaPlatforms_MediaId_PlatformId_CountryCode",
                table: "MediaPlatforms",
                columns: new[] { "MediaId", "PlatformId", "CountryCode" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodePlatforms_EpisodeId_PlatformId_CountryCode",
                table: "EpisodePlatforms",
                columns: new[] { "EpisodeId", "PlatformId", "CountryCode" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MediaPlatforms_MediaId_PlatformId_CountryCode",
                table: "MediaPlatforms");

            migrationBuilder.DropIndex(
                name: "IX_EpisodePlatforms_EpisodeId_PlatformId_CountryCode",
                table: "EpisodePlatforms");

            // The old schema has room for one link per platform, so one country is kept: Türkiye when it is there.
            migrationBuilder.Sql("""
                DELETE FROM "MediaPlatforms" a USING "MediaPlatforms" b
                WHERE a."MediaId" = b."MediaId" AND a."PlatformId" = b."PlatformId"
                  AND NOT a."IsDeleted" AND NOT b."IsDeleted" AND (b."CountryCode" = 'TR' OR (a."CountryCode" <> 'TR' AND a."CountryCode" < b."CountryCode"))
                  AND a."Id" <> b."Id";
                DELETE FROM "EpisodePlatforms" a USING "EpisodePlatforms" b
                WHERE a."EpisodeId" = b."EpisodeId" AND a."PlatformId" = b."PlatformId"
                  AND NOT a."IsDeleted" AND NOT b."IsDeleted" AND (b."CountryCode" = 'TR' OR (a."CountryCode" <> 'TR' AND a."CountryCode" < b."CountryCode"))
                  AND a."Id" <> b."Id";
                """);

            migrationBuilder.DropColumn(
                name: "CountryCodes",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "MediaPlatforms");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "EpisodePlatforms");

            migrationBuilder.CreateIndex(
                name: "IX_MediaPlatforms_MediaId_PlatformId",
                table: "MediaPlatforms",
                columns: new[] { "MediaId", "PlatformId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodePlatforms_EpisodeId_PlatformId",
                table: "EpisodePlatforms",
                columns: new[] { "EpisodeId", "PlatformId" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }
    }
}
