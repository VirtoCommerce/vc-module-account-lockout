using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtoCommerce.AccountLockout.Data.SqlServer.Migrations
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
                    Id = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    StoreId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    UserType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    EventType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EventDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InactiveSince = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PolicyDays = table.Column<int>(type: "int", nullable: true),
                    Initiator = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Details = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LockoutJournalEntry", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserInactivityState",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    WarningDay = table.Column<int>(type: "int", nullable: true),
                    WarningDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LockedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UnlockedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SkipReason = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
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
