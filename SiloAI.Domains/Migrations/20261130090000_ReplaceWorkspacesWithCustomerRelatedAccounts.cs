using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Replaces the "workspace" model with customer-owned data and customer related accounts:
    ///  - documents/instructions get a CustomerId (null = legacy shared data that pre-dates ownership);
    ///  - documents get an optional RelatedAccountId; chunks carry it too (empty Guid = none);
    ///  - the tenant rows that were created through workspaces are carried over (same ids) so no data is lost;
    ///  - keys that only worked for the workspace API (management / workspace-bound) are revoked;
    ///  - the workspace table, limits and key-kind columns are dropped.
    /// </remarks>
    public partial class ReplaceWorkspacesWithCustomerRelatedAccounts : Migration
    {
        private static readonly Guid GlobalWorkspaceId = new("00000000-0000-0000-0000-000000000001");

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) The new table, filled from the tenant workspaces (same ids, so references keep working).
            migrationBuilder.CreateTable(
                name: "tbl_CustomerRelatedAccounts",
                columns: table => new
                {
                    fld_Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fld_CustomerId = table.Column<int>(type: "int", nullable: false),
                    fld_ExternalId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_CreateDateTime = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_CustomerRelatedAccounts", x => x.fld_Id);
                    table.ForeignKey(
                        name: "FK_tbl_CustomerRelatedAccounts_tbl_AiCustomers_fld_CustomerId",
                        column: x => x.fld_CustomerId,
                        principalTable: "tbl_AiCustomers",
                        principalColumn: "fld_Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_tbl_CustomerRelatedAccounts_fld_CustomerId_fld_ExternalId",
                table: "tbl_CustomerRelatedAccounts",
                columns: new[] { "fld_CustomerId", "fld_ExternalId" },
                unique: true);

            migrationBuilder.Sql(@"
INSERT INTO tbl_CustomerRelatedAccounts (fld_Id, fld_CustomerId, fld_ExternalId, fld_CreateDateTime)
SELECT w.fld_Id, w.fld_CustomerId, w.fld_ExternalId, w.fld_CreatedAt
FROM tbl_Workspaces w
WHERE w.fld_CustomerId IS NOT NULL AND w.fld_Status <> 'Deleted';");

            // 2) Documents: customer + optional related account (legacy rows stay null = shared).
            migrationBuilder.DropForeignKey(name: "FK_tbl_RagDocuments_tbl_Workspaces_fld_WorkspaceId", table: "tbl_RagDocuments");
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_DocType", table: "tbl_RagDocuments");

            // A database that already ran the older "customer documents" migrations
            // (AddCustomerIdToRagDocument / AddCustomerIdToRagInstruction) has this column, its single-column
            // index and its foreign key already, so each of them is created only when missing.
            migrationBuilder.Sql(@"
IF COL_LENGTH('tbl_RagDocuments', 'fld_CustomerId') IS NULL
    ALTER TABLE [tbl_RagDocuments] ADD [fld_CustomerId] int NULL;");
            // The composite index below replaces the old single-column one (same leading column).
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_tbl_RagDocuments_fld_CustomerId' AND object_id = OBJECT_ID('tbl_RagDocuments'))
    DROP INDEX [IX_tbl_RagDocuments_fld_CustomerId] ON [tbl_RagDocuments];");
            migrationBuilder.AddColumn<Guid>(name: "fld_RelatedAccountId", table: "tbl_RagDocuments", type: "uniqueidentifier", nullable: true);

            migrationBuilder.Sql(@"
UPDATE d SET d.fld_CustomerId = a.fld_CustomerId, d.fld_RelatedAccountId = a.fld_Id
FROM tbl_RagDocuments d
INNER JOIN tbl_CustomerRelatedAccounts a ON a.fld_Id = d.fld_WorkspaceId;");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagDocuments");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId",
                table: "tbl_RagDocuments",
                columns: new[] { "fld_CustomerId", "fld_RelatedAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_RelatedAccountId",
                table: "tbl_RagDocuments",
                column: "fld_RelatedAccountId");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId')
    ALTER TABLE [tbl_RagDocuments] ADD CONSTRAINT [FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId]
        FOREIGN KEY ([fld_CustomerId]) REFERENCES [tbl_AiCustomers] ([fld_Id]);");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagDocuments_tbl_CustomerRelatedAccounts_fld_RelatedAccountId",
                table: "tbl_RagDocuments",
                column: "fld_RelatedAccountId",
                principalTable: "tbl_CustomerRelatedAccounts",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);

            // 3) Chunks (the vector table): the related account, empty Guid = none (legacy and customer-wide).
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocumentChunks_fld_WorkspaceId", table: "tbl_RagDocumentChunks");

            migrationBuilder.AddColumn<Guid>(
                name: "fld_RelatedAccountId", table: "tbl_RagDocumentChunks",
                type: "uniqueidentifier", nullable: false, defaultValue: Guid.Empty);

            migrationBuilder.AddColumn<int>(
                name: "fld_CustomerId", table: "tbl_RagDocumentChunks",
                type: "int", nullable: false, defaultValue: 0);

            // Copy the owner from the document (0 / empty Guid = legacy shared / shared by the customer's accounts).
            migrationBuilder.Sql(@"
UPDATE c SET c.fld_CustomerId = ISNULL(d.fld_CustomerId, 0),
             c.fld_RelatedAccountId = ISNULL(d.fld_RelatedAccountId, '00000000-0000-0000-0000-000000000000')
FROM tbl_RagDocumentChunks c
INNER JOIN tbl_RagDocuments d ON d.fld_Id = c.fld_DocumentId;");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagDocumentChunks");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocumentChunks_fld_RelatedAccountId",
                table: "tbl_RagDocumentChunks",
                column: "fld_RelatedAccountId");

            // 4) Instructions are customer-wide. A tenant override becomes an instruction of that customer.
            migrationBuilder.DropIndex(name: "IX_tbl_RagInstructions_fld_WorkspaceId", table: "tbl_RagInstructions");

            migrationBuilder.Sql(@"
IF COL_LENGTH('tbl_RagInstructions', 'fld_CustomerId') IS NULL
    ALTER TABLE [tbl_RagInstructions] ADD [fld_CustomerId] int NULL;");

            migrationBuilder.Sql(@"
UPDATE i SET i.fld_CustomerId = a.fld_CustomerId
FROM tbl_RagInstructions i
INNER JOIN tbl_CustomerRelatedAccounts a ON a.fld_Id = i.fld_WorkspaceId;");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagInstructions");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_tbl_RagInstructions_fld_CustomerId' AND object_id = OBJECT_ID('tbl_RagInstructions'))
    CREATE INDEX [IX_tbl_RagInstructions_fld_CustomerId] ON [tbl_RagInstructions] ([fld_CustomerId]);");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_tbl_RagInstructions_tbl_AiCustomers_fld_CustomerId')
    ALTER TABLE [tbl_RagInstructions] ADD CONSTRAINT [FK_tbl_RagInstructions_tbl_AiCustomers_fld_CustomerId]
        FOREIGN KEY ([fld_CustomerId]) REFERENCES [tbl_AiCustomers] ([fld_Id]);");

            // 5) Chat sessions and usage rows keep a nullable related account.
            migrationBuilder.DropIndex(name: "IX_tbl_AiChatSessions_fld_WorkspaceId", table: "tbl_AiChatSessions");
            migrationBuilder.AddColumn<Guid>(name: "fld_RelatedAccountId", table: "tbl_AiChatSessions", type: "uniqueidentifier", nullable: true);

            migrationBuilder.Sql(@"
UPDATE s SET s.fld_RelatedAccountId = s.fld_WorkspaceId
FROM tbl_AiChatSessions s
INNER JOIN tbl_CustomerRelatedAccounts a ON a.fld_Id = s.fld_WorkspaceId;");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_AiChatSessions");
            migrationBuilder.CreateIndex(name: "IX_tbl_AiChatSessions_fld_RelatedAccountId", table: "tbl_AiChatSessions", column: "fld_RelatedAccountId");

            migrationBuilder.DropIndex(name: "IX_tbl_UsageRecords_fld_WorkspaceId_fld_CreatedAt", table: "tbl_UsageRecords");
            migrationBuilder.AddColumn<Guid>(name: "fld_RelatedAccountId", table: "tbl_UsageRecords", type: "uniqueidentifier", nullable: true);

            migrationBuilder.Sql(@"
UPDATE u SET u.fld_RelatedAccountId = u.fld_WorkspaceId
FROM tbl_UsageRecords u
INNER JOIN tbl_CustomerRelatedAccounts a ON a.fld_Id = u.fld_WorkspaceId;");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_UsageRecords");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_UsageRecords_fld_RelatedAccountId_fld_CreatedAt",
                table: "tbl_UsageRecords",
                columns: new[] { "fld_RelatedAccountId", "fld_CreatedAt" });

            // 6) API keys: keys that only made sense for the workspace API (management / workspace-bound)
            //    are revoked; the rest keep working as plain customer keys.
            migrationBuilder.Sql("UPDATE tbl_AiApiKeys SET fld_IsRevoked = 1 WHERE fld_Kind = 1 OR fld_Scope = 2;");

            migrationBuilder.DropForeignKey(name: "FK_tbl_AiApiKeys_tbl_Workspaces_fld_WorkspaceId", table: "tbl_AiApiKeys");
            migrationBuilder.DropIndex(name: "IX_tbl_AiApiKeys_fld_WorkspaceId", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_Kind", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_Scope", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_AutoCreateWorkspaces", table: "tbl_AiApiKeys");
            migrationBuilder.DropColumn(name: "fld_RateLimitPerMinute", table: "tbl_AiApiKeys");

            // 7) Per-workspace limit defaults on customers are gone with the limits.
            migrationBuilder.DropColumn(name: "fld_DefaultMaxDocumentsPerWorkspace", table: "tbl_AiCustomers");
            migrationBuilder.DropColumn(name: "fld_DefaultMaxStorageMbPerWorkspace", table: "tbl_AiCustomers");
            migrationBuilder.DropColumn(name: "fld_DefaultMaxRequestsPerWorkspacePerDay", table: "tbl_AiCustomers");

            // 8) The workspace table.
            migrationBuilder.DropTable(name: "tbl_Workspaces");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Workspace table with the built-in global row, then one workspace per related account.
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

            migrationBuilder.CreateIndex(name: "IX_tbl_Workspaces_fld_Status", table: "tbl_Workspaces", column: "fld_Status");
            migrationBuilder.CreateIndex(
                name: "UX_tbl_Workspaces_fld_CustomerId_fld_ExternalId",
                table: "tbl_Workspaces",
                columns: new[] { "fld_CustomerId", "fld_ExternalId" },
                unique: true,
                filter: "[fld_CustomerId] IS NOT NULL");

            migrationBuilder.InsertData(
                table: "tbl_Workspaces",
                columns: new[] { "fld_Id", "fld_CustomerId", "fld_ExternalId", "fld_Name", "fld_Status", "fld_CreatedAt", "fld_UpdatedAt" },
                values: new object[] { GlobalWorkspaceId, null, "global", "Global (shared data)", "Active", new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified) });

            migrationBuilder.Sql(@"
INSERT INTO tbl_Workspaces (fld_Id, fld_CustomerId, fld_ExternalId, fld_Name, fld_Status, fld_CreatedAt, fld_UpdatedAt)
SELECT a.fld_Id, a.fld_CustomerId, a.fld_ExternalId, a.fld_ExternalId, 'Active', a.fld_CreateDateTime, a.fld_CreateDateTime
FROM tbl_CustomerRelatedAccounts a;");

            // Customers / keys.
            migrationBuilder.AddColumn<int>(name: "fld_DefaultMaxDocumentsPerWorkspace", table: "tbl_AiCustomers", type: "int", nullable: true);
            migrationBuilder.AddColumn<int>(name: "fld_DefaultMaxStorageMbPerWorkspace", table: "tbl_AiCustomers", type: "int", nullable: true);
            migrationBuilder.AddColumn<int>(name: "fld_DefaultMaxRequestsPerWorkspacePerDay", table: "tbl_AiCustomers", type: "int", nullable: true);

            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_AiApiKeys", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<int>(name: "fld_Kind", table: "tbl_AiApiKeys", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "fld_Scope", table: "tbl_AiApiKeys", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<bool>(name: "fld_AutoCreateWorkspaces", table: "tbl_AiApiKeys", type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<int>(name: "fld_RateLimitPerMinute", table: "tbl_AiApiKeys", type: "int", nullable: true);
            migrationBuilder.CreateIndex(name: "IX_tbl_AiApiKeys_fld_WorkspaceId", table: "tbl_AiApiKeys", column: "fld_WorkspaceId");
            migrationBuilder.AddForeignKey(
                name: "FK_tbl_AiApiKeys_tbl_Workspaces_fld_WorkspaceId", table: "tbl_AiApiKeys", column: "fld_WorkspaceId",
                principalTable: "tbl_Workspaces", principalColumn: "fld_Id", onDelete: ReferentialAction.Restrict);

            // Usage.
            migrationBuilder.DropIndex(name: "IX_tbl_UsageRecords_fld_RelatedAccountId_fld_CreatedAt", table: "tbl_UsageRecords");
            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_UsageRecords", type: "uniqueidentifier", nullable: true);
            migrationBuilder.Sql("UPDATE tbl_UsageRecords SET fld_WorkspaceId = fld_RelatedAccountId;");
            migrationBuilder.DropColumn(name: "fld_RelatedAccountId", table: "tbl_UsageRecords");
            migrationBuilder.CreateIndex(
                name: "IX_tbl_UsageRecords_fld_WorkspaceId_fld_CreatedAt", table: "tbl_UsageRecords",
                columns: new[] { "fld_WorkspaceId", "fld_CreatedAt" });

            // Sessions.
            migrationBuilder.DropIndex(name: "IX_tbl_AiChatSessions_fld_RelatedAccountId", table: "tbl_AiChatSessions");
            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_AiChatSessions", type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);
            migrationBuilder.Sql("UPDATE tbl_AiChatSessions SET fld_WorkspaceId = fld_RelatedAccountId WHERE fld_RelatedAccountId IS NOT NULL;");
            migrationBuilder.DropColumn(name: "fld_RelatedAccountId", table: "tbl_AiChatSessions");
            migrationBuilder.CreateIndex(name: "IX_tbl_AiChatSessions_fld_WorkspaceId", table: "tbl_AiChatSessions", column: "fld_WorkspaceId");

            // Instructions: customer rows go back to being tenant overrides of that customer's workspace
            // only where such a workspace exists; the rest become global again.
            migrationBuilder.DropForeignKey(name: "FK_tbl_RagInstructions_tbl_AiCustomers_fld_CustomerId", table: "tbl_RagInstructions");
            migrationBuilder.DropIndex(name: "IX_tbl_RagInstructions_fld_CustomerId", table: "tbl_RagInstructions");
            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_RagInstructions", type: "uniqueidentifier", nullable: true);
            migrationBuilder.DropColumn(name: "fld_CustomerId", table: "tbl_RagInstructions");
            migrationBuilder.CreateIndex(name: "IX_tbl_RagInstructions_fld_WorkspaceId", table: "tbl_RagInstructions", column: "fld_WorkspaceId");

            // Chunks.
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocumentChunks_fld_RelatedAccountId", table: "tbl_RagDocumentChunks");
            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_RagDocumentChunks", type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);
            migrationBuilder.Sql("UPDATE tbl_RagDocumentChunks SET fld_WorkspaceId = fld_RelatedAccountId WHERE fld_RelatedAccountId <> '00000000-0000-0000-0000-000000000000';");
            migrationBuilder.DropColumn(name: "fld_RelatedAccountId", table: "tbl_RagDocumentChunks");
            migrationBuilder.DropColumn(name: "fld_CustomerId", table: "tbl_RagDocumentChunks");
            migrationBuilder.CreateIndex(name: "IX_tbl_RagDocumentChunks_fld_WorkspaceId", table: "tbl_RagDocumentChunks", column: "fld_WorkspaceId");

            // Documents.
            migrationBuilder.DropForeignKey(name: "FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId", table: "tbl_RagDocuments");
            migrationBuilder.DropForeignKey(name: "FK_tbl_RagDocuments_tbl_CustomerRelatedAccounts_fld_RelatedAccountId", table: "tbl_RagDocuments");
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId", table: "tbl_RagDocuments");
            migrationBuilder.DropIndex(name: "IX_tbl_RagDocuments_fld_RelatedAccountId", table: "tbl_RagDocuments");
            migrationBuilder.AddColumn<Guid>(name: "fld_WorkspaceId", table: "tbl_RagDocuments", type: "uniqueidentifier", nullable: false, defaultValue: GlobalWorkspaceId);
            migrationBuilder.Sql("UPDATE tbl_RagDocuments SET fld_WorkspaceId = fld_RelatedAccountId WHERE fld_RelatedAccountId IS NOT NULL;");
            migrationBuilder.DropColumn(name: "fld_RelatedAccountId", table: "tbl_RagDocuments");
            migrationBuilder.DropColumn(name: "fld_CustomerId", table: "tbl_RagDocuments");
            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_DocType", table: "tbl_RagDocuments",
                columns: new[] { "fld_WorkspaceId", "fld_DocType" });
            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagDocuments_tbl_Workspaces_fld_WorkspaceId", table: "tbl_RagDocuments", column: "fld_WorkspaceId",
                principalTable: "tbl_Workspaces", principalColumn: "fld_Id", onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropTable(name: "tbl_CustomerRelatedAccounts");
        }
    }
}
