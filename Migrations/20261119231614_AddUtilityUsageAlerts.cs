using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AddUtilityUsageAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UtilityAlertPolicies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IncreasePercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityAlertPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UtilityAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UtilityReadingId = table.Column<int>(type: "int", nullable: false),
                    Utility = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    PreviousUsage = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    CurrentUsage = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ThresholdPercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UtilityAlerts_UtilityReadings_UtilityReadingId",
                        column: x => x.UtilityReadingId,
                        principalTable: "UtilityReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "UtilityAlertPolicies",
                columns: new[] { "Id", "IncreasePercent" },
                values: new object[] { 1, null });

            migrationBuilder.CreateIndex(
                name: "IX_UtilityAlerts_UtilityReadingId_Utility",
                table: "UtilityAlerts",
                columns: new[] { "UtilityReadingId", "Utility" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UtilityAlertPolicies");

            migrationBuilder.DropTable(
                name: "UtilityAlerts");
        }
    }
}
