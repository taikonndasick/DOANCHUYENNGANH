using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomUtilityBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PayerResidentProfileId",
                table: "Payments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UtilityReadingId",
                table: "Invoices",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UtilityRateBands",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Utility = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    UpperLimit = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityRateBands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UtilityReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApartmentId = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<DateOnly>(type: "date", nullable: false),
                    OldElectricity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    NewElectricity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    OldWater = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    NewWater = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ElectricityPhoto = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    WaterPhoto = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityReadings", x => x.Id);
                    table.CheckConstraint("CK_UtilityReadings_Meters", "[OldElectricity] >= 0 AND [NewElectricity] >= [OldElectricity] AND [OldWater] >= 0 AND [NewWater] >= [OldWater]");
                    table.ForeignKey(
                        name: "FK_UtilityReadings_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UtilityInvoiceLine",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UtilityReadingId = table.Column<int>(type: "int", nullable: false),
                    Utility = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityInvoiceLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UtilityInvoiceLine_UtilityReadings_UtilityReadingId",
                        column: x => x.UtilityReadingId,
                        principalTable: "UtilityReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PayerResidentProfileId",
                table: "Payments",
                column: "PayerResidentProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_UtilityReadingId",
                table: "Invoices",
                column: "UtilityReadingId",
                unique: true,
                filter: "[UtilityReadingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UtilityInvoiceLine_UtilityReadingId",
                table: "UtilityInvoiceLine",
                column: "UtilityReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_UtilityRateBands_Utility_Tier",
                table: "UtilityRateBands",
                columns: new[] { "Utility", "Tier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UtilityReadings_ApartmentId_Period",
                table: "UtilityReadings",
                columns: new[] { "ApartmentId", "Period" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_UtilityReadings_UtilityReadingId",
                table: "Invoices",
                column: "UtilityReadingId",
                principalTable: "UtilityReadings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_ResidentProfiles_PayerResidentProfileId",
                table: "Payments",
                column: "PayerResidentProfileId",
                principalTable: "ResidentProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_UtilityReadings_UtilityReadingId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Payments_ResidentProfiles_PayerResidentProfileId",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "UtilityInvoiceLine");

            migrationBuilder.DropTable(
                name: "UtilityRateBands");

            migrationBuilder.DropTable(
                name: "UtilityReadings");

            migrationBuilder.DropIndex(
                name: "IX_Payments_PayerResidentProfileId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_UtilityReadingId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "PayerResidentProfileId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "UtilityReadingId",
                table: "Invoices");
        }
    }
}
