using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class AddResidenceContracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResidenceContracts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ContractNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ResidentProfileId = table.Column<int>(type: "int", nullable: false),
                    ApartmentId = table.Column<int>(type: "int", nullable: false),
                    RoomRegistrationRequestId = table.Column<int>(type: "int", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MonthlyPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Deposit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SignedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecordedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResidenceContracts", x => x.Id);
                    table.CheckConstraint("CK_ResidenceContracts_Dates", "[EndDate] > [StartDate]");
                    table.ForeignKey(
                        name: "FK_ResidenceContracts_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResidenceContracts_ResidentProfiles_ResidentProfileId",
                        column: x => x.ResidentProfileId,
                        principalTable: "ResidentProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResidenceContracts_StudentRequestForms_RoomRegistrationRequestId",
                        column: x => x.RoomRegistrationRequestId,
                        principalTable: "StudentRequestForms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResidenceHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResidenceContractId = table.Column<int>(type: "int", nullable: false),
                    ApartmentId = table.Column<int>(type: "int", nullable: false),
                    MovedInAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MovedOutAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MoveOutReason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResidenceHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResidenceHistories_Apartments_ApartmentId",
                        column: x => x.ApartmentId,
                        principalTable: "Apartments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResidenceHistories_ResidenceContracts_ResidenceContractId",
                        column: x => x.ResidenceContractId,
                        principalTable: "ResidenceContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceContracts_ApartmentId",
                table: "ResidenceContracts",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceContracts_ContractNumber",
                table: "ResidenceContracts",
                column: "ContractNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceContracts_ResidentProfileId",
                table: "ResidenceContracts",
                column: "ResidentProfileId",
                unique: true,
                filter: "[Status] = N'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceContracts_RoomRegistrationRequestId",
                table: "ResidenceContracts",
                column: "RoomRegistrationRequestId",
                unique: true,
                filter: "[RoomRegistrationRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceHistories_ApartmentId",
                table: "ResidenceHistories",
                column: "ApartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ResidenceHistories_ResidenceContractId",
                table: "ResidenceHistories",
                column: "ResidenceContractId",
                unique: true,
                filter: "[MovedOutAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResidenceHistories");

            migrationBuilder.DropTable(
                name: "ResidenceContracts");
        }
    }
}
