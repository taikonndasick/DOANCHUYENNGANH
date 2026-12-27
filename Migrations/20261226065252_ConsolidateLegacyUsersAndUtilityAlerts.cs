using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidateLegacyUsersAndUtilityAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Legacy credentials must be migrated explicitly before the old table can be removed.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM dbo.Users WITH (TABLOCKX, HOLDLOCK))
                    THROW 51001, 'Legacy Users contains accounts. Migrate them to Identity before applying this migration.', 1;
                """);

            migrationBuilder.AddColumn<decimal>(
                name: "ChiSoKyNay",
                table: "CanhBaoThongMinhs",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ChiSoKyTruoc",
                table: "CanhBaoThongMinhs",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HienThiDienNuoc",
                table: "CanhBaoThongMinhs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "NguongTangPhanTram",
                table: "CanhBaoThongMinhs",
                type: "decimal(7,2)",
                precision: 7,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE c
                SET ChiSoKyTruoc = u.PreviousUsage, ChiSoKyNay = u.CurrentUsage,
                    NguongTangPhanTram = u.ThresholdPercent, HienThiDienNuoc = 1
                FROM dbo.CanhBaoThongMinhs AS c
                JOIN dbo.UtilityAlerts AS u
                  ON c.LoaiDoiTuong = N'ChiSoDienNuoc'
                 AND c.MaDoiTuong = u.UtilityReadingId AND c.LoaiCanhBao = u.Utility;

                INSERT dbo.CanhBaoThongMinhs
                    (LoaiCanhBao, LoaiDoiTuong, MaDoiTuong, TieuDe, NoiDung, MucDo,
                     DeXuatXuLy, TrangThai, NgayPhatHien, ChiSoKyTruoc, ChiSoKyNay,
                     NguongTangPhanTram, HienThiDienNuoc)
                SELECT u.Utility, N'ChiSoDienNuoc', u.UtilityReadingId,
                       CONCAT(N'Tiêu thụ ', u.Utility, N' tăng bất thường'),
                       CONCAT(N'Phòng ', a.ApartmentCode, N': ', u.PreviousUsage, N' → ', u.CurrentUsage),
                       N'CanhBao', N'Kiểm tra chỉ số và thiết bị.', N'ChuaXuLy', u.CreatedAt,
                       u.PreviousUsage, u.CurrentUsage, u.ThresholdPercent, 1
                FROM dbo.UtilityAlerts AS u
                JOIN dbo.UtilityReadings AS r ON r.Id = u.UtilityReadingId
                JOIN dbo.Apartments AS a ON a.Id = r.ApartmentId
                WHERE NOT EXISTS (
                    SELECT 1 FROM dbo.CanhBaoThongMinhs AS c
                    WHERE c.LoaiDoiTuong = N'ChiSoDienNuoc'
                      AND c.MaDoiTuong = u.UtilityReadingId AND c.LoaiCanhBao = u.Utility);
                """);

            migrationBuilder.DropTable(name: "UtilityAlerts");
            migrationBuilder.DropTable(name: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Password = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Username = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UtilityAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UtilityReadingId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrentUsage = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    PreviousUsage = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ThresholdPercent = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                    Utility = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false)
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

            migrationBuilder.CreateIndex(
                name: "IX_UtilityAlerts_UtilityReadingId_Utility",
                table: "UtilityAlerts",
                columns: new[] { "UtilityReadingId", "Utility" },
                unique: true);

            migrationBuilder.Sql("""
                INSERT dbo.UtilityAlerts (UtilityReadingId, CreatedAt, CurrentUsage, PreviousUsage, ThresholdPercent, Utility)
                SELECT c.MaDoiTuong, c.NgayPhatHien, c.ChiSoKyNay, c.ChiSoKyTruoc, c.NguongTangPhanTram, c.LoaiCanhBao
                FROM dbo.CanhBaoThongMinhs AS c
                JOIN dbo.UtilityReadings AS r ON r.Id = c.MaDoiTuong
                WHERE c.LoaiDoiTuong = N'ChiSoDienNuoc' AND c.HienThiDienNuoc = 1
                  AND c.ChiSoKyNay IS NOT NULL AND c.ChiSoKyTruoc IS NOT NULL AND c.NguongTangPhanTram IS NOT NULL;
                """);

            migrationBuilder.DropColumn(name: "ChiSoKyNay", table: "CanhBaoThongMinhs");
            migrationBuilder.DropColumn(name: "ChiSoKyTruoc", table: "CanhBaoThongMinhs");
            migrationBuilder.DropColumn(name: "HienThiDienNuoc", table: "CanhBaoThongMinhs");
            migrationBuilder.DropColumn(name: "NguongTangPhanTram", table: "CanhBaoThongMinhs");
        }
    }
}
