using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKTX.Migrations
{
    /// <inheritdoc />
    public partial class ManageKnowledgeContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "DormKnowledgeArticles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NoiQuy");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "DormKnowledgeArticles",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "PublicReviewed",
                table: "DormKnowledgeArticles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "DormKnowledgeArticles",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "DormKnowledgeArticles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Nhap");

            migrationBuilder.AddColumn<string>(
                name: "Version",
                table: "DormKnowledgeArticles",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "1.0");

            migrationBuilder.AddColumn<string>(
                name: "WorkflowKey",
                table: "DormKnowledgeArticles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            // Preserve legacy article contents; they require review before becoming visible.
            migrationBuilder.Sql("UPDATE [DormKnowledgeArticles] SET [Code] = N'CU-' + CONVERT(nvarchar(20), [Id]);");

            migrationBuilder.CreateIndex(
                name: "IX_DormKnowledgeArticles_Code",
                table: "DormKnowledgeArticles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DormKnowledgeArticles_WorkflowKey",
                table: "DormKnowledgeArticles",
                column: "WorkflowKey",
                unique: true,
                filter: "[Category] = N'HuongDan' AND [Status] = N'DaDuyet'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Knowledge_Category",
                table: "DormKnowledgeArticles",
                sql: "[Category] IN (N'NoiQuy', N'HuongDan')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Knowledge_Public",
                table: "DormKnowledgeArticles",
                sql: "[PublicReviewed] = 0 OR [Status] = N'DaDuyet'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Knowledge_Status",
                table: "DormKnowledgeArticles",
                sql: "[Status] IN (N'Nhap', N'DaDuyet')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Knowledge_Workflow",
                table: "DormKnowledgeArticles",
                sql: "([Category] <> N'HuongDan' OR [WorkflowKey] IS NOT NULL) AND ([WorkflowKey] IS NULL OR [WorkflowKey] IN (N'checkout', N'transfer', N'renew', N'absence', N'repair'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DormKnowledgeArticles_Code",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropIndex(
                name: "IX_DormKnowledgeArticles_WorkflowKey",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Knowledge_Category",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Knowledge_Public",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Knowledge_Status",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Knowledge_Workflow",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "PublicReviewed",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "DormKnowledgeArticles");

            migrationBuilder.DropColumn(
                name: "WorkflowKey",
                table: "DormKnowledgeArticles");
        }
    }
}
