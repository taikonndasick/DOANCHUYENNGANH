using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AlertWorkOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RepairWorkOrders_StudentRequestFormId",
                table: "RepairWorkOrders");

            migrationBuilder.AlterColumn<int>(
                name: "StudentRequestFormId",
                table: "RepairWorkOrders",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<long>(
                name: "CanhBaoId",
                table: "RepairWorkOrders",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkDescription",
                table: "RepairWorkOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkTitle",
                table: "RepairWorkOrders",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RepairWorkOrders_CanhBaoId",
                table: "RepairWorkOrders",
                column: "CanhBaoId",
                unique: true,
                filter: "[CanhBaoId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RepairWorkOrders_StudentRequestFormId",
                table: "RepairWorkOrders",
                column: "StudentRequestFormId",
                unique: true,
                filter: "[StudentRequestFormId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_RepairWorkOrders_CanhBaoThongMinhs_CanhBaoId",
                table: "RepairWorkOrders",
                column: "CanhBaoId",
                principalTable: "CanhBaoThongMinhs",
                principalColumn: "MaCanhBao",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RepairWorkOrders_CanhBaoThongMinhs_CanhBaoId",
                table: "RepairWorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_RepairWorkOrders_CanhBaoId",
                table: "RepairWorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_RepairWorkOrders_StudentRequestFormId",
                table: "RepairWorkOrders");

            migrationBuilder.DropColumn(
                name: "CanhBaoId",
                table: "RepairWorkOrders");

            migrationBuilder.DropColumn(
                name: "WorkDescription",
                table: "RepairWorkOrders");

            migrationBuilder.DropColumn(
                name: "WorkTitle",
                table: "RepairWorkOrders");

            migrationBuilder.AlterColumn<int>(
                name: "StudentRequestFormId",
                table: "RepairWorkOrders",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RepairWorkOrders_StudentRequestFormId",
                table: "RepairWorkOrders",
                column: "StudentRequestFormId",
                unique: true);
        }
    }
}
