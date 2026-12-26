using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialEconomySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Content = table.Column<string>(type: "jsonb", nullable: false),
                    OccurredOnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    Error = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Content = table.Column<string>(type: "jsonb", nullable: false),
                    OccurredOnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedOnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Error = table.Column<string>(type: "text", nullable: true),
                    RetryCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EffectiveFromUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuestTickets = table.Column<int>(type: "integer", nullable: false),
                    HoneymoonDays = table.Column<int>(type: "integer", nullable: false),
                    DailyTickets = table.Column<int>(type: "integer", nullable: false),
                    RatingsPerReward = table.Column<int>(type: "integer", nullable: false),
                    TicketsPerReward = table.Column<int>(type: "integer", nullable: false),
                    MaxRatingTicketsPerDay = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketRules", x => x.Id);
                    table.CheckConstraint("CK_TicketRules_Limits", "\"GuestTickets\" BETWEEN 0 AND 1000 AND \"HoneymoonDays\" BETWEEN 0 AND 365 AND \"DailyTickets\" BETWEEN 0 AND 1000\nAND \"RatingsPerReward\" BETWEEN 1 AND 1000 AND \"TicketsPerReward\" BETWEEN 0 AND 1000 AND \"MaxRatingTicketsPerDay\" BETWEEN 0 AND 1000\nAND \"TicketsPerReward\" <= \"MaxRatingTicketsPerDay\"");
                });

            migrationBuilder.CreateTable(
                name: "TicketWallets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IsGuest = table.Column<bool>(type: "boolean", nullable: false),
                    IsPremium = table.Column<bool>(type: "boolean", nullable: false),
                    HoneymoonEndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    QuotaRemaining = table.Column<int>(type: "integer", nullable: false),
                    QuotaDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EarnedTickets = table.Column<int>(type: "integer", nullable: false),
                    RatingProgress = table.Column<int>(type: "integer", nullable: false),
                    RatingTicketsToday = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    ModifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ModifiedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketWallets", x => x.Id);
                    table.CheckConstraint("CK_TicketWallets_NotNegative", "\"QuotaRemaining\" >= 0 AND \"EarnedTickets\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "RatedMedia",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MediaId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RatedMedia", x => new { x.UserId, x.MediaId });
                    table.ForeignKey(
                        name: "FK_RatedMedia_TicketWallets_UserId",
                        column: x => x.UserId,
                        principalTable: "TicketWallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TicketSpends",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uuid", nullable: false),
                    SpentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketSpends", x => new { x.UserId, x.IdempotencyKey });
                    table.ForeignKey(
                        name: "FK_TicketSpends_TicketWallets_UserId",
                        column: x => x.UserId,
                        principalTable: "TicketWallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "TicketRules",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "DailyTickets", "DeletedAtUtc", "DeletedBy", "EffectiveFromUtc", "GuestTickets", "HoneymoonDays", "IsDeleted", "MaxRatingTicketsPerDay", "ModifiedAtUtc", "ModifiedBy", "RatingsPerReward", "TicketsPerReward" },
                values: new object[] { new Guid("0197f0a0-0000-7000-8000-000000000001"), new DateTime(2026, 12, 26, 0, 0, 0, 0, DateTimeKind.Utc), "initial-migration", 15, null, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, 14, false, 9, null, null, 3, 3 });

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_Processed",
                table: "InboxMessages",
                column: "ProcessedAtUtc",
                filter: "\"ProcessedAtUtc\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Pending",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "\"ProcessedOnUtc\" IS NULL AND \"RetryCount\" < 3");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Processed",
                table: "OutboxMessages",
                column: "ProcessedOnUtc",
                filter: "\"ProcessedOnUtc\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TicketRules_EffectiveFromUtc",
                table: "TicketRules",
                column: "EffectiveFromUtc",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InboxMessages");

            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "RatedMedia");

            migrationBuilder.DropTable(
                name: "TicketRules");

            migrationBuilder.DropTable(
                name: "TicketSpends");

            migrationBuilder.DropTable(
                name: "TicketWallets");
        }
    }
}
