using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class ConfigureRoomCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedGender",
                table: "Buildings",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RoomTypeCapacity",
                table: "Apartments",
                type: "int",
                nullable: true);

            // Older installations can already have this table from SQL setup scripts.
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.FormTemplates', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.FormTemplates (
                        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_FormTemplates PRIMARY KEY,
                        Name nvarchar(max) NOT NULL,
                        Type nvarchar(450) NOT NULL,
                        Description nvarchar(max) NULL,
                        Icon nvarchar(max) NOT NULL,
                        TemplateFilePath nvarchar(max) NULL,
                        OriginalFileName nvarchar(max) NULL,
                        IsActive bit NOT NULL,
                        IsTemporary bit NOT NULL,
                        CreatedAt datetime2 NOT NULL DEFAULT GETDATE()
                    );
                END;
                IF COL_LENGTH(N'dbo.FormTemplates', N'Type') BETWEEN 2 AND 900
                   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                   WHERE object_id = OBJECT_ID(N'dbo.FormTemplates') AND name = N'IX_FormTemplates_Type')
                    CREATE INDEX IX_FormTemplates_Type ON dbo.FormTemplates ([Type]);
                """);

            migrationBuilder.CreateTable(
                name: "RoomTypes",
                columns: table => new
                {
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    MonthlyPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypes", x => x.Capacity);
                    table.CheckConstraint("CK_RoomTypes_Capacity", "[Capacity] IN (2, 4, 6, 8)");
                });

            migrationBuilder.InsertData(
                table: "RoomTypes",
                columns: new[] { "Capacity", "MonthlyPrice" },
                values: new object[,]
                {
                    { 2, null },
                    { 4, null },
                    { 6, null },
                    { 8, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Apartments_RoomTypeCapacity",
                table: "Apartments",
                column: "RoomTypeCapacity");

            migrationBuilder.Sql("""
                UPDATE dbo.Buildings SET AllowedGender = N'Nam' WHERE Code IN (N'A1', N'A2', N'C1');
                UPDATE dbo.Buildings SET AllowedGender = N'Nữ' WHERE Code IN (N'B1', N'B2', N'C2');

                UPDATE a SET RoomTypeCapacity = rt.Capacity
                FROM dbo.Apartments a
                JOIN dbo.RoomTypes rt ON rt.Capacity = a.MaxOccupancy;

                UPDATE rt SET MonthlyPrice = rates.ExistingPrice
                FROM dbo.RoomTypes rt
                JOIN (
                    SELECT RoomTypeCapacity, MIN(RoomPrice) AS ExistingPrice
                    FROM dbo.Apartments
                    WHERE RoomTypeCapacity IS NOT NULL
                    GROUP BY RoomTypeCapacity
                    HAVING MIN(RoomPrice) = MAX(RoomPrice) AND MIN(RoomPrice) > 0
                ) rates ON rates.RoomTypeCapacity = rt.Capacity;
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Apartments_RoomTypes_RoomTypeCapacity",
                table: "Apartments",
                column: "RoomTypeCapacity",
                principalTable: "RoomTypes",
                principalColumn: "Capacity");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Apartments_RoomTypes_RoomTypeCapacity",
                table: "Apartments");

            // Preserve existing form templates when rolling back the room catalog.

            migrationBuilder.DropTable(
                name: "RoomTypes");

            migrationBuilder.DropIndex(
                name: "IX_Apartments_RoomTypeCapacity",
                table: "Apartments");

            migrationBuilder.DropColumn(
                name: "AllowedGender",
                table: "Buildings");

            migrationBuilder.DropColumn(
                name: "RoomTypeCapacity",
                table: "Apartments");
        }
    }
}
