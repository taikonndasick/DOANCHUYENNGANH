using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AlignWeek6Report : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaGiuongDich",
                table: "StudentRequestForms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscrepancyFeedback",
                table: "RoomHandovers",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaGiuong",
                table: "ResidenceHistories",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaGiuong",
                table: "ResidenceContracts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Explanation",
                table: "DisciplineRecords",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExplanationReviewedAt",
                table: "DisciplineRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExplanationSubmittedAt",
                table: "DisciplineRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresExplanation",
                table: "DisciplineRecords",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "DisciplineRecords",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CanhBaoThongMinhs",
                columns: table => new
                {
                    MaCanhBao = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoaiCanhBao = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LoaiDoiTuong = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MaDoiTuong = table.Column<int>(type: "int", nullable: false),
                    TieuDe = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MucDo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DeXuatXuLy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NgayPhatHien = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CanhBaoThongMinhs", x => x.MaCanhBao);
                });

            migrationBuilder.CreateTable(
                name: "DangKyRaVaoTamVangs",
                columns: table => new
                {
                    MaDangKy = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaSinhVien = table.Column<int>(type: "int", nullable: false),
                    LoaiDangKy = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ThoiGianBatDau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ThoiGianKetThuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LyDo = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MaNguoiDuyet = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    NgayDuyet = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LyDoTuChoi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DangKyRaVaoTamVangs", x => x.MaDangKy);
                    table.CheckConstraint("CK_Absence_Status", "[TrangThai] IN (N'ChoDuyet', N'DaDuyet', N'TuChoi', N'DaHuy')");
                    table.CheckConstraint("CK_Absence_Time", "[ThoiGianKetThuc] >= [ThoiGianBatDau]");
                    table.CheckConstraint("CK_Absence_Type", "[LoaiDangKy] IN (N'RaSom', N'VeTre', N'TamVangQuaDem')");
                    table.ForeignKey(
                        name: "FK_DangKyRaVaoTamVangs_AspNetUsers_MaNguoiDuyet",
                        column: x => x.MaNguoiDuyet,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DangKyRaVaoTamVangs_ResidentProfiles_MaSinhVien",
                        column: x => x.MaSinhVien,
                        principalTable: "ResidentProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Giuongs",
                columns: table => new
                {
                    MaGiuong = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhong = table.Column<int>(type: "int", nullable: false),
                    SoGiuong = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Giuongs", x => x.MaGiuong);
                    table.CheckConstraint("CK_Giuongs_TrangThai", "[TrangThai] IN (N'Trong', N'GiuCho', N'DangO', N'BaoTri')");
                    table.ForeignKey(
                        name: "FK_Giuongs_Apartments_MaPhong",
                        column: x => x.MaPhong,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Prepare numbered beds for existing rooms without inventing which
            // student occupies each bed. An administrator maps legacy contracts
            // to the actual beds in the Bed screen after applying the migration.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM Apartments WHERE MaxOccupancy < 1 OR MaxOccupancy > 1000)
    THROW 51000, N'Sức chứa phòng không hợp lệ; cần đối soát trước khi tạo giường.', 1;
DECLARE @MaxBeds int = (SELECT ISNULL(MAX(MaxOccupancy), 0) FROM Apartments);
;WITH Numbers AS (
    SELECT 1 AS N
    UNION ALL SELECT N + 1 FROM Numbers WHERE N < @MaxBeds
)
INSERT INTO Giuongs (MaPhong, SoGiuong, TrangThai)
SELECT a.Id, CONVERT(nvarchar(20), n.N), N'Trong'
FROM Apartments a JOIN Numbers n ON n.N <= a.MaxOccupancy
OPTION (MAXRECURSION 1000);");

            migrationBuilder.CreateTable(
                name: "NhatKyHeThongs",
                columns: table => new
                {
                    MaNhatKy = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaTaiKhoan = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    HanhDong = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TenBang = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MaBanGhi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DuLieuCuJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DuLieuMoiJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThoiGian = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhatKyHeThongs", x => x.MaNhatKy);
                    table.CheckConstraint("CK_Audit_NewJson", "[DuLieuMoiJson] IS NULL OR ISJSON([DuLieuMoiJson]) = 1");
                    table.CheckConstraint("CK_Audit_OldJson", "[DuLieuCuJson] IS NULL OR ISJSON([DuLieuCuJson]) = 1");
                    table.ForeignKey(
                        name: "FK_NhatKyHeThongs_AspNetUsers_MaTaiKhoan",
                        column: x => x.MaTaiKhoan,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentRequestForms_MaGiuongDich",
                table: "StudentRequestForms",
                column: "MaGiuongDich");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceHistories_MaGiuong",
                table: "ResidenceHistories",
                column: "MaGiuong",
                unique: true,
                filter: "[MaGiuong] IS NOT NULL AND [MovedOutAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceContracts_MaGiuong",
                table: "ResidenceContracts",
                column: "MaGiuong",
                unique: true,
                filter: "[MaGiuong] IS NOT NULL AND [Status] IN (N'Draft', N'Active')");

            migrationBuilder.CreateIndex(
                name: "IX_CanhBaoThongMinhs_LoaiCanhBao_LoaiDoiTuong_MaDoiTuong",
                table: "CanhBaoThongMinhs",
                columns: new[] { "LoaiCanhBao", "LoaiDoiTuong", "MaDoiTuong" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DangKyRaVaoTamVangs_MaNguoiDuyet",
                table: "DangKyRaVaoTamVangs",
                column: "MaNguoiDuyet");

            migrationBuilder.CreateIndex(
                name: "IX_DangKyRaVaoTamVangs_MaSinhVien",
                table: "DangKyRaVaoTamVangs",
                column: "MaSinhVien");

            migrationBuilder.CreateIndex(
                name: "IX_Giuongs_MaPhong_SoGiuong",
                table: "Giuongs",
                columns: new[] { "MaPhong", "SoGiuong" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyHeThongs_MaTaiKhoan",
                table: "NhatKyHeThongs",
                column: "MaTaiKhoan");

            migrationBuilder.AddForeignKey(
                name: "FK_ResidenceContracts_Giuongs_MaGiuong",
                table: "ResidenceContracts",
                column: "MaGiuong",
                principalTable: "Giuongs",
                principalColumn: "MaGiuong",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ResidenceHistories_Giuongs_MaGiuong",
                table: "ResidenceHistories",
                column: "MaGiuong",
                principalTable: "Giuongs",
                principalColumn: "MaGiuong",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentRequestForms_Giuongs_MaGiuongDich",
                table: "StudentRequestForms",
                column: "MaGiuongDich",
                principalTable: "Giuongs",
                principalColumn: "MaGiuong",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ResidenceContracts_Giuongs_MaGiuong",
                table: "ResidenceContracts");

            migrationBuilder.DropForeignKey(
                name: "FK_ResidenceHistories_Giuongs_MaGiuong",
                table: "ResidenceHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentRequestForms_Giuongs_MaGiuongDich",
                table: "StudentRequestForms");

            migrationBuilder.DropTable(
                name: "CanhBaoThongMinhs");

            migrationBuilder.DropTable(
                name: "DangKyRaVaoTamVangs");

            migrationBuilder.DropTable(
                name: "Giuongs");

            migrationBuilder.DropTable(
                name: "NhatKyHeThongs");

            migrationBuilder.DropIndex(
                name: "IX_StudentRequestForms_MaGiuongDich",
                table: "StudentRequestForms");

            migrationBuilder.DropIndex(
                name: "IX_ResidenceHistories_MaGiuong",
                table: "ResidenceHistories");

            migrationBuilder.DropIndex(
                name: "IX_ResidenceContracts_MaGiuong",
                table: "ResidenceContracts");

            migrationBuilder.DropColumn(
                name: "MaGiuongDich",
                table: "StudentRequestForms");

            migrationBuilder.DropColumn(
                name: "DiscrepancyFeedback",
                table: "RoomHandovers");

            migrationBuilder.DropColumn(
                name: "MaGiuong",
                table: "ResidenceHistories");

            migrationBuilder.DropColumn(
                name: "MaGiuong",
                table: "ResidenceContracts");

            migrationBuilder.DropColumn(
                name: "Explanation",
                table: "DisciplineRecords");

            migrationBuilder.DropColumn(
                name: "ExplanationReviewedAt",
                table: "DisciplineRecords");

            migrationBuilder.DropColumn(
                name: "ExplanationSubmittedAt",
                table: "DisciplineRecords");

            migrationBuilder.DropColumn(
                name: "RequiresExplanation",
                table: "DisciplineRecords");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "DisciplineRecords");
        }
    }
}
