using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class MonthlyBillingAndDirectRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProposedLeaderId",
                table: "UtilityReadings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaDotDangKy",
                table: "StudentRegistrations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaPhongMongMuon",
                table: "StudentRegistrations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BillingPeriod",
                table: "Invoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceKind",
                table: "Invoices",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ResidenceContractId",
                table: "Invoices",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChiTietHoaDons",
                columns: table => new
                {
                    MaChiTiet = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaHoaDon = table.Column<int>(type: "int", nullable: false),
                    MaDichVu = table.Column<int>(type: "int", nullable: true),
                    MaChiSo = table.Column<int>(type: "int", nullable: true),
                    TenKhoanThu = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGia = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ThanhTien = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietHoaDons", x => x.MaChiTiet);
                    table.ForeignKey(
                        name: "FK_ChiTietHoaDons_Invoices_MaHoaDon",
                        column: x => x.MaHoaDon,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChiTietHoaDons_Services_MaDichVu",
                        column: x => x.MaDichVu,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChiTietHoaDons_UtilityReadings_MaChiSo",
                        column: x => x.MaChiSo,
                        principalTable: "UtilityReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentRegistrations_MaDotDangKy",
                table: "StudentRegistrations",
                column: "MaDotDangKy");

            migrationBuilder.CreateIndex(
                name: "IX_StudentRegistrations_MaPhongMongMuon",
                table: "StudentRegistrations",
                column: "MaPhongMongMuon");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ResidenceContractId_BillingPeriod_InvoiceKind",
                table: "Invoices",
                columns: new[] { "ResidenceContractId", "BillingPeriod", "InvoiceKind" },
                unique: true,
                filter: "[ResidenceContractId] IS NOT NULL AND [BillingPeriod] IS NOT NULL AND [Status] <> N'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietHoaDons_MaChiSo",
                table: "ChiTietHoaDons",
                column: "MaChiSo");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietHoaDons_MaDichVu",
                table: "ChiTietHoaDons",
                column: "MaDichVu");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietHoaDons_MaHoaDon",
                table: "ChiTietHoaDons",
                column: "MaHoaDon");

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_ResidenceContracts_ResidenceContractId",
                table: "Invoices",
                column: "ResidenceContractId",
                principalTable: "ResidenceContracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRegistrations_Apartments_MaPhongMongMuon",
                table: "StudentRegistrations",
                column: "MaPhongMongMuon",
                principalTable: "Apartments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRegistrations_RegistrationPeriods_MaDotDangKy",
                table: "StudentRegistrations",
                column: "MaDotDangKy",
                principalTable: "RegistrationPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_ResidenceContracts_ResidenceContractId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRegistrations_Apartments_MaPhongMongMuon",
                table: "StudentRegistrations");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRegistrations_RegistrationPeriods_MaDotDangKy",
                table: "StudentRegistrations");

            migrationBuilder.DropTable(
                name: "ChiTietHoaDons");

            migrationBuilder.DropIndex(
                name: "IX_StudentRegistrations_MaDotDangKy",
                table: "StudentRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_StudentRegistrations_MaPhongMongMuon",
                table: "StudentRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ResidenceContractId_BillingPeriod_InvoiceKind",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ProposedLeaderId",
                table: "UtilityReadings");

            migrationBuilder.DropColumn(
                name: "MaDotDangKy",
                table: "StudentRegistrations");

            migrationBuilder.DropColumn(
                name: "MaPhongMongMuon",
                table: "StudentRegistrations");

            migrationBuilder.DropColumn(
                name: "BillingPeriod",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "InvoiceKind",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ResidenceContractId",
                table: "Invoices");
        }
    }
}
