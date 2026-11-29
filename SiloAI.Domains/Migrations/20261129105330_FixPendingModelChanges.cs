using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces");

            migrationBuilder.CreateIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces",
                columns: new[] { "fld_CustomerId", "fld_ExternalId" },
                unique: true,
                filter: "[fld_CustomerId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces");

            migrationBuilder.CreateIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces",
                columns: new[] { "fld_CustomerId", "fld_ExternalId" },
                unique: true);
        }
    }
}
