using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameImdbRatingToRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ImdbVotes",
                table: "Media",
                newName: "VoteCount");

            migrationBuilder.RenameColumn(
                name: "ImdbRating",
                table: "Media",
                newName: "Rating");

            migrationBuilder.RenameColumn(
                name: "ImdbRating",
                table: "Episodes",
                newName: "Rating");

            migrationBuilder.RenameIndex(
                name: "IX_Episodes_ImdbRating",
                table: "Episodes",
                newName: "IX_Episodes_Rating");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "VoteCount",
                table: "Media",
                newName: "ImdbVotes");

            migrationBuilder.RenameColumn(
                name: "Rating",
                table: "Media",
                newName: "ImdbRating");

            migrationBuilder.RenameColumn(
                name: "Rating",
                table: "Episodes",
                newName: "ImdbRating");

            migrationBuilder.RenameIndex(
                name: "IX_Episodes_Rating",
                table: "Episodes",
                newName: "IX_Episodes_ImdbRating");
        }
    }
}
