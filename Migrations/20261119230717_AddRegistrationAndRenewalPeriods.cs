using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AddRegistrationAndRenewalPeriods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RegistrationPeriodId",
                table: "StudentRequestForms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RenewalContractId",
                table: "StudentRequestForms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RoomAssetId",
                table: "StudentRequestForms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecipientResidentId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegistrationPeriods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OpensAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosesAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResidenceStart = table.Column<DateOnly>(type: "date", nullable: false),
                    ResidenceEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    RenewalFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationPeriods", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentRequestForms_RegistrationPeriodId_ResidentProfileId",
                table: "StudentRequestForms",
                columns: new[] { "RegistrationPeriodId", "ResidentProfileId" },
                unique: true,
                filter: "[RegistrationPeriodId] IS NOT NULL AND [RenewalContractId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudentRequestForms_RenewalContractId",
                table: "StudentRequestForms",
                column: "RenewalContractId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentRequestForms_RoomAssetId",
                table: "StudentRequestForms",
                column: "RoomAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientResidentId",
                table: "Notifications",
                column: "RecipientResidentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_ResidentProfiles_RecipientResidentId",
                table: "Notifications",
                column: "RecipientResidentId",
                principalTable: "ResidentProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRequestForms_RegistrationPeriods_RegistrationPeriodId",
                table: "StudentRequestForms",
                column: "RegistrationPeriodId",
                principalTable: "RegistrationPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRequestForms_ResidenceContracts_RenewalContractId",
                table: "StudentRequestForms",
                column: "RenewalContractId",
                principalTable: "ResidenceContracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRequestForms_RoomAssets_RoomAssetId",
                table: "StudentRequestForms",
                column: "RoomAssetId",
                principalTable: "RoomAssets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_ResidentProfiles_RecipientResidentId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRequestForms_RegistrationPeriods_RegistrationPeriodId",
                table: "StudentRequestForms");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRequestForms_ResidenceContracts_RenewalContractId",
                table: "StudentRequestForms");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRequestForms_RoomAssets_RoomAssetId",
                table: "StudentRequestForms");

            migrationBuilder.DropTable(
                name: "RegistrationPeriods");

            migrationBuilder.DropIndex(
                name: "IX_StudentRequestForms_RegistrationPeriodId_ResidentProfileId",
                table: "StudentRequestForms");

            migrationBuilder.DropIndex(
                name: "IX_StudentRequestForms_RenewalContractId",
                table: "StudentRequestForms");

            migrationBuilder.DropIndex(
                name: "IX_StudentRequestForms_RoomAssetId",
                table: "StudentRequestForms");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RecipientResidentId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "RegistrationPeriodId",
                table: "StudentRequestForms");

            migrationBuilder.DropColumn(
                name: "RenewalContractId",
                table: "StudentRequestForms");

            migrationBuilder.DropColumn(
                name: "RoomAssetId",
                table: "StudentRequestForms");

            migrationBuilder.DropColumn(
                name: "RecipientResidentId",
                table: "Notifications");
        }
    }
}
