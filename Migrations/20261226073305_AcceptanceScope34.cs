using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AcceptanceScope34 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChiTietHoaDons_Services_MaDichVu",
                table: "ChiTietHoaDons");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_ServiceBookings_ServiceBookingId",
                table: "Invoices");

            migrationBuilder.AddColumn<DateTime>(
                name: "AbsenceFrom",
                table: "StudentRequestForms",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AbsenceUntil",
                table: "StudentRequestForms",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedById",
                table: "StudentRequestForms",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "MaHoaDon",
                table: "ChiTietHoaDons",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "Tier",
                table: "ChiTietHoaDons",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                ;WITH LegacyLines AS (
                    SELECT l.*, i.Id AS InvoiceId,
                        ROW_NUMBER() OVER (PARTITION BY l.UtilityReadingId, l.Utility, l.Quantity, l.UnitPrice, l.Amount ORDER BY l.Id) AS RowNumber
                    FROM dbo.UtilityInvoiceLine l
                    JOIN dbo.Invoices i ON i.UtilityReadingId = l.UtilityReadingId
                ), InvoiceLines AS (
                    SELECT d.MaChiTiet, i.Id AS InvoiceId, d.TenKhoanThu, d.SoLuong, d.DonGia, d.ThanhTien,
                        ROW_NUMBER() OVER (PARTITION BY i.Id, d.TenKhoanThu, d.SoLuong, d.DonGia, d.ThanhTien ORDER BY d.MaChiTiet) AS RowNumber
                    FROM dbo.ChiTietHoaDons d
                    JOIN dbo.Invoices i ON i.Id = d.MaHoaDon AND i.UtilityReadingId IS NOT NULL
                )
                UPDATE d SET d.Tier = l.Tier, d.MaChiSo = l.UtilityReadingId
                FROM dbo.ChiTietHoaDons d
                JOIN InvoiceLines n ON n.MaChiTiet = d.MaChiTiet
                JOIN LegacyLines l ON l.InvoiceId = n.InvoiceId AND l.Utility = n.TenKhoanThu
                    AND l.Quantity = n.SoLuong AND l.UnitPrice = n.DonGia AND l.Amount = n.ThanhTien
                    AND l.RowNumber = n.RowNumber;

                IF EXISTS (
                    SELECT 1
                    FROM dbo.Invoices i
                    CROSS APPLY (SELECT COUNT(*) AS LineCount FROM dbo.UtilityInvoiceLine l
                        WHERE l.UtilityReadingId = i.UtilityReadingId) old
                    CROSS APPLY (SELECT COUNT(*) AS LineCount, COUNT(CASE WHEN d.Tier > 0 THEN 1 END) AS Matched
                        FROM dbo.ChiTietHoaDons d WHERE d.MaHoaDon = i.Id) currentLines
                    WHERE old.LineCount > 0 AND currentLines.LineCount > 0
                        AND (old.LineCount <> currentLines.LineCount OR currentLines.Matched <> old.LineCount))
                    THROW 51034, 'Utility details do not match legacy pricing. Review before consolidating.', 1;

                INSERT dbo.ChiTietHoaDons (MaHoaDon, MaChiSo, TenKhoanThu, SoLuong, DonGia, ThanhTien, Tier)
                SELECT i.Id, l.UtilityReadingId, l.Utility, l.Quantity, l.UnitPrice, l.Amount, l.Tier
                FROM dbo.UtilityInvoiceLine l
                LEFT JOIN dbo.Invoices i ON i.UtilityReadingId = l.UtilityReadingId
                WHERE i.Id IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.ChiTietHoaDons d WHERE d.MaHoaDon = i.Id);

                UPDATE i SET Description = CONCAT(NULLIF(i.Description, N''),
                    CASE WHEN NULLIF(i.Description, N'') IS NULL THEN N'' ELSE N' | ' END,
                    N'Dịch vụ: ', s.Name, N' (phiếu cũ #', b.Id, N')')
                FROM dbo.Invoices i
                JOIN dbo.ServiceBookings b ON b.Id = i.ServiceBookingId
                JOIN dbo.Services s ON s.Id = b.ServiceId;

                INSERT dbo.ChiTietHoaDons (MaHoaDon, TenKhoanThu, SoLuong, DonGia, ThanhTien, Tier)
                SELECT i.Id, LEFT(s.Name, 150), 1, i.TotalAmount, i.TotalAmount, 0
                FROM dbo.Invoices i
                JOIN dbo.ServiceBookings b ON b.Id = i.ServiceBookingId
                JOIN dbo.Services s ON s.Id = b.ServiceId
                WHERE NOT EXISTS (SELECT 1 FROM dbo.ChiTietHoaDons d WHERE d.MaHoaDon = i.Id);

                UPDATE d SET TenKhoanThu = LEFT(s.Name, 150)
                FROM dbo.ChiTietHoaDons d JOIN dbo.Services s ON s.Id = d.MaDichVu
                WHERE LTRIM(RTRIM(d.TenKhoanThu)) = N'';

                -- The former table did not store a submission timestamp. Use the review time
                -- or the start of the absence to sort archived requests.
                INSERT dbo.StudentRequestForms
                    (ResidentProfileId, FormType, Title, Content, Status, CreatedAt,
                    ReviewedAt, RejectReason, AbsenceFrom, AbsenceUntil, ReviewedById)
                SELECT MaSinhVien, LoaiDangKy,
                    CASE LoaiDangKy WHEN N'RaSom' THEN N'Đăng ký ra sớm'
                      WHEN N'VeTre' THEN N'Đăng ký về trễ' ELSE N'Đăng ký tạm vắng qua đêm' END,
                    LyDo, TrangThai, COALESCE(NgayDuyet, ThoiGianBatDau),
                    NgayDuyet, LyDoTuChoi, ThoiGianBatDau, ThoiGianKetThuc, MaNguoiDuyet
                FROM dbo.DangKyRaVaoTamVangs;
                """);

            migrationBuilder.DropTable(
                name: "DangKyRaVaoTamVangs");

            migrationBuilder.DropTable(
                name: "FormTemplates");

            migrationBuilder.DropTable(
                name: "HealthInsuranceDeclarations");

            migrationBuilder.DropTable(
                name: "MedicalRegistrations");

            migrationBuilder.DropTable(
                name: "ResidentCards");

            migrationBuilder.DropTable(
                name: "ServiceBookings");

            migrationBuilder.DropTable(
                name: "SurveyResponses");

            migrationBuilder.DropTable(
                name: "UtilityInvoiceLine");

            migrationBuilder.DropTable(
                name: "Vehicles");

            migrationBuilder.DropTable(
                name: "Services");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ServiceBookingId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_ChiTietHoaDons_MaDichVu",
                table: "ChiTietHoaDons");

            migrationBuilder.DropColumn(
                name: "ServiceBookingId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "MaDichVu",
                table: "ChiTietHoaDons");

            migrationBuilder.CreateIndex(
                name: "IX_StudentRequestForms_ReviewedById",
                table: "StudentRequestForms",
                column: "ReviewedById");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudentRequests_Absence",
                table: "StudentRequestForms",
                sql: "[FormType] NOT IN (N'RaSom', N'VeTre', N'TamVangQuaDem') OR ([AbsenceFrom] IS NOT NULL AND [AbsenceUntil] IS NOT NULL AND [AbsenceUntil] >= [AbsenceFrom] AND [Status] IN (N'ChoDuyet', N'DaDuyet', N'TuChoi', N'DaHuy'))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChiTietHoaDon_Nguon",
                table: "ChiTietHoaDons",
                sql: "[MaHoaDon] IS NOT NULL OR [MaChiSo] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRequestForms_AspNetUsers_ReviewedById",
                table: "StudentRequestForms",
                column: "ReviewedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Restore a copy of the pre-migration backup to recover the retired tables and their data.");
        }
    }
}
