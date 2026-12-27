using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AdoptWordBedStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Giuongs_TrangThai",
                table: "Giuongs");

            migrationBuilder.Sql("UPDATE dbo.Giuongs SET TrangThai = N'Het' WHERE TrangThai = N'DangO';");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Giuongs_TrangThai",
                table: "Giuongs",
                sql: "[TrangThai] IN (N'Trong', N'GiuCho', N'Het', N'BaoTri')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Giuongs_TrangThai",
                table: "Giuongs");

            migrationBuilder.Sql("UPDATE dbo.Giuongs SET TrangThai = N'DangO' WHERE TrangThai = N'Het';");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Giuongs_TrangThai",
                table: "Giuongs",
                sql: "[TrangThai] IN (N'Trong', N'GiuCho', N'DangO', N'BaoTri')");
        }
    }
}
