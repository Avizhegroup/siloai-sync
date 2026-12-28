using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformWorkspaces : Migration
    {
        // Fixed id of the built-in global workspace (WorkspaceDefaults.GlobalId).
        private static readonly Guid GlobalWorkspaceId = new("00000000-0000-0000-0000-000000000001");

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) The workspace table and its indexes.
            migrationBuilder.CreateTable(
                name: "tbl_Workspaces",
                columns: table => new
                {
                    fld_Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fld_CustomerId = table.Column<int>(type: "int", nullable: true),
                    fld_ExternalId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    fld_MaxDocuments = table.Column<int>(type: "int", nullable: true),
                    fld_MaxStorageMb = table.Column<int>(type: "int", nullable: true),
                    fld_MaxRequestsPerDay = table.Column<int>(type: "int", nullable: true),
                    fld_CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    fld_UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    fld_DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_Workspaces", x => x.fld_Id);
                    table.ForeignKey(
                        name: "FK_tbl_Workspaces_tbl_AiCustomers_fld_CustomerId",
                        column: x => x.fld_CustomerId,
                        principalTable: "tbl_AiCustomers",
                        principalColumn: "fld_Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces",
                columns: new[] { "fld_CustomerId", "fld_ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_Workspaces_fld_Status",
                table: "tbl_Workspaces",
                column: "fld_Status");

            // 2) Seed the built-in global workspace. Everything that exists today belongs to it, so
            //    admin users and keys without workspace scope keep working on the same data.
            migrationBuilder.InsertData(
                table: "tbl_Workspaces",
                columns: new[] { "fld_Id", "fld_CustomerId", "fld_ExternalId", "fld_Name", "fld_Status", "fld_CreatedAt", "fld_UpdatedAt" },
                values: new object[] { GlobalWorkspaceId, null, "global", "Global (shared data)", "Active", new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified) });

            // 3) Workspace id on the data tables. The default value back-fills every existing row
            //    with the global workspace in the same statement (no separate update pass).
            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_RagDocuments",
                type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);

            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_RagDocumentChunks",
                type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);

            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_AiChatSessions",
                type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);

            // Instructions and usage rows keep NULL for "global / not attributed" — nothing to back-fill.
            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_RagInstructions",
                type: "uniqueidentifier", nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_UsageRecords",
                type: "uniqueidentifier", nullable: true);

            // 4) API keys: kind and scope default to Runtime + Legacy, i.e. exactly today's behavior.
            migrationBuilder.AddColumn<int>(
                name: "fld_Kind", table: "tbl_AiApiKeys",
                type: "int", nullable: false, defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "fld_Scope", table: "tbl_AiApiKeys",
                type: "int", nullable: false, defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "fld_WorkspaceId", table: "tbl_AiApiKeys",
                type: "uniqueidentifier", nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "fld_AutoCreateWorkspaces", table: "tbl_AiApiKeys",
                type: "bit", nullable: false, defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "fld_RateLimitPerMinute", table: "tbl_AiApiKeys",
                type: "int", nullable: true);

            // 5) Customer defaults for workspace limits (null = unlimited).
            migrationBuilder.AddColumn<int>(
                name: "fld_DefaultMaxDocumentsPerWorkspace", table: "tbl_AiCustomers",
                type: "int", nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "fld_DefaultMaxStorageMbPerWorkspace", table: "tbl_AiCustomers",
                type: "int", nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "fld_DefaultMaxRequestsPerWorkspacePerDay", table: "tbl_AiCustomers",
                type: "int", nullable: true);

            // 6) Indexes and foreign keys.
            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_DocType",
                table: "tbl_RagDocuments",
                columns: new[] { "fld_WorkspaceId", "fld_DocType" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocumentChunks_fld_WorkspaceId",
                table: "tbl_RagDocumentChunks",
                column: "fld_WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagInstructions_fld_WorkspaceId",
                table: "tbl_RagInstructions",
                column: "fld_WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_AiChatSessions_fld_WorkspaceId",
                table: "tbl_AiChatSessions",
                column: "fld_WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_UsageRecords_fld_WorkspaceId_fld_CreatedAt",
                table: "tbl_UsageRecords",
                columns: new[] { "fld_WorkspaceId", "fld_CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_AiApiKeys_fld_WorkspaceId",
                table: "tbl_AiApiKeys",
                column: "fld_WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagDocuments_tbl_Workspaces_fld_WorkspaceId",
                table: "tbl_RagDocuments",
                column: "fld_WorkspaceId",
                principalTable: "tbl_Workspaces",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_AiApiKeys_tbl_Workspaces_fld_WorkspaceId",
                table: "tbl_AiApiKeys",
                column: "fld_WorkspaceId",
                principalTable: "tbl_Workspaces",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_tbl_RagDocuments_tbl_Workspaces_fld_WorkspaceId", table: "tbl_RagDocuments");
            migrationBuilder.DropForeignKey(name: "FK_tbl_AiApiKeys_tbl_Workspaces_fld_WorkspaceId", table: "tbl_AiApiKeys");

            migrationBuilder.DropIndex(name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_DocType", table: "tbl_RagDocuments");
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocumentChunks_fld_WorkspaceId", table: "tbl_RagDocumentChunks");
            migrationBuilder.DropIndex(name: "IX_tbl_RagInstructions_fld_WorkspaceId", table: "tbl_RagInstructions");
            migrationBuilder.DropIndex(name: "IX_tbl_AiChatSessions_fld_WorkspaceId", table: "tbl_AiChatSessions");
            migrationBuilder.DropIndex(name: "IX_tbl_UsageRecords_fld_WorkspaceId_fld_CreatedAt", table: "tbl_UsageRecords");
            migrationBuilder.DropIndex(name: "IX_tbl_AiApiKeys_fld_WorkspaceId", table: "tbl_AiApiKeys");

            migrationBuilder.DropColumn(name: "fld_DefaultMaxDocumentsPerWorkspace", table: "tbl_AiCustomers");
            migrationBuilder.DropColumn(name: "fld_DefaultMaxStorageMbPerWorkspace", table: "tbl_AiCustomers");
            migrationBuilder.DropColumn(name: "fld_DefaultMaxRequestsPerWorkspacePerDay", table: "tbl_AiCustomers");

            migrationBuilder.DropColumn(name: "fld_Kind", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_Scope", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_AutoCreateWorkspaces", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_RateLimitPerMinute", table: "tbl_AiApiKeys");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_UsageRecords");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagInstructions");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_AiChatSessions");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagDocumentChunks");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagDocuments");

            migrationBuilder.DropTable(name: "tbl_Workspaces");
        }
    }
}
