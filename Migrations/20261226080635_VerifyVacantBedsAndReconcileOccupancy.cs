using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class VerifyVacantBedsAndReconcileOccupancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DaXacNhanTrong",
                table: "Giuongs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Keep the room-level reservation for every legacy occupant. Existing
            // profiles do not identify actual bed positions, so no bed is assigned here.
            migrationBuilder.Sql("""
                UPDATE a
                SET CurrentOccupancy = o.Occupants,
                    Status = CASE WHEN a.Status IN (N'Bảo trì', N'Ngưng sử dụng') THEN a.Status
                        WHEN o.Occupants >= a.MaxOccupancy THEN N'Đã đầy' ELSE N'Còn chỗ' END
                FROM dbo.Apartments a
                CROSS APPLY (
                    SELECT COUNT(*) AS Occupants
                    FROM dbo.ResidentProfiles r WHERE r.ApartmentId = a.Id
                        AND r.Status IN (N'Đang ở', N'Active', N'Chờ ký', N'Chờ thanh toán')
                ) o
                WHERE a.CurrentOccupancy <> o.Occupants
                    OR (a.Status NOT IN (N'Bảo trì', N'Ngưng sử dụng')
                        AND a.Status <> CASE WHEN o.Occupants >= a.MaxOccupancy THEN N'Đã đầy' ELSE N'Còn chỗ' END);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DaXacNhanTrong",
                table: "Giuongs");
        }
    }
}
