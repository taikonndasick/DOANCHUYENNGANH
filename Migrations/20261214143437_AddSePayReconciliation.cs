using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AddSePayReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MaThanhToan",
                table: "Payments",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MoiTruong",
                table: "Payments",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GiaoDichDoiSoats",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaGiaoDichSePay = table.Column<long>(type: "bigint", nullable: false),
                    MoiTruong = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    MaThanhToan = table.Column<int>(type: "int", nullable: true),
                    NoiDungThanhToan = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MaThamChieu = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SoTien = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LyDo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    NgayNhan = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GiaoDichDoiSoats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GiaoDichDoiSoats_Payments_MaThanhToan",
                        column: x => x.MaThanhToan,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_MaThanhToan",
                table: "Payments",
                column: "MaThanhToan",
                unique: true,
                filter: "[MaThanhToan] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GiaoDichDoiSoats_MaThanhToan",
                table: "GiaoDichDoiSoats",
                column: "MaThanhToan");

            migrationBuilder.CreateIndex(
                name: "IX_GiaoDichDoiSoats_MoiTruong_MaGiaoDichSePay",
                table: "GiaoDichDoiSoats",
                columns: new[] { "MoiTruong", "MaGiaoDichSePay" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GiaoDichDoiSoats");

            migrationBuilder.DropIndex(
                name: "IX_Payments_MaThanhToan",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "MaThanhToan",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "MoiTruong",
                table: "Payments");
        }
    }
}
