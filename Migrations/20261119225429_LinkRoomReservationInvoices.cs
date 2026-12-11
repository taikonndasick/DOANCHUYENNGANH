using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class LinkRoomReservationInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoomRegistrationRequestId",
                table: "Invoices",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("""
                WITH matches AS (
                    SELECT i.Id AS InvoiceId, f.Id AS RequestId,
                           COUNT(*) OVER (PARTITION BY i.Id) AS InvoicesMatches,
                           COUNT(*) OVER (PARTITION BY f.Id) AS RequestsMatches
                    FROM dbo.Invoices i
                    JOIN dbo.ResidentProfiles r ON r.Id = i.ResidentProfileId
                    JOIN dbo.Apartments a ON a.Id = r.ApartmentId
                    JOIN dbo.StudentRequestForms f ON f.ResidentProfileId = r.Id
                    WHERE r.Status = N'Chờ thanh toán' AND i.Status = N'Unpaid'
                      AND i.ServiceBookingId IS NULL AND i.DueDate IS NOT NULL
                      AND LEFT(i.Description, LEN(CONCAT(N'Phí đăng ký nhận phòng ', a.ApartmentCode, N' - '))) =
                          CONCAT(N'Phí đăng ký nhận phòng ', a.ApartmentCode, N' - ')
                      AND f.FormType = N'Đăng ký phòng' AND f.Status = N'Đã duyệt'
                      AND LEFT(REPLACE(f.Content, CHAR(13), N''),
                               LEN(CONCAT(N'MaPhong: ', a.Id, CHAR(10)))) = CONCAT(N'MaPhong: ', a.Id, CHAR(10))
                      AND f.ReviewedAt BETWEEN DATEADD(second, -60, i.CreatedAt) AND DATEADD(second, 60, i.CreatedAt)
                )
                UPDATE i SET RoomRegistrationRequestId = m.RequestId
                FROM dbo.Invoices i JOIN matches m ON m.InvoiceId = i.Id
                WHERE m.InvoicesMatches = 1 AND m.RequestsMatches = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_RoomRegistrationRequestId",
                table: "Invoices",
                column: "RoomRegistrationRequestId",
                unique: true,
                filter: "[RoomRegistrationRequestId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_StudentRequestForms_RoomRegistrationRequestId",
                table: "Invoices",
                column: "RoomRegistrationRequestId",
                principalTable: "StudentRequestForms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_StudentRequestForms_RoomRegistrationRequestId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_RoomRegistrationRequestId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "RoomRegistrationRequestId",
                table: "Invoices");
        }
    }
}
