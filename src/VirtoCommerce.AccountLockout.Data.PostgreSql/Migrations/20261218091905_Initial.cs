using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtoCommerce.AccountLockout.Data.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LockoutJournalEntry",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    UserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    StoreId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    UserType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    EventType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EventDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    InactiveSince = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PolicyDays = table.Column<int>(type: "integer", nullable: true),
                    Initiator = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    Details = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LockoutJournalEntry", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserInactivityState",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    WarningDay = table.Column<int>(type: "integer", nullable: true),
                    WarningDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LockedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UnlockedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SkipReason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInactivityState", x => x.UserId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LockoutJournalEntry_EventDate",
                table: "LockoutJournalEntry",
                column: "EventDate");

            migrationBuilder.CreateIndex(
                name: "IX_LockoutJournalEntry_UserId_EventDate",
                table: "LockoutJournalEntry",
                columns: new[] { "UserId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInactivityState_LockedDate",
                table: "UserInactivityState",
                column: "LockedDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserInactivityState_WarningDay",
                table: "UserInactivityState",
                column: "WarningDay");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LockoutJournalEntry");

            migrationBuilder.DropTable(
                name: "UserInactivityState");
        }
    }
}
