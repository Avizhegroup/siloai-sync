using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Introduces workspaces (groups of customers that share RAG knowledge):
    ///  - every customer belongs to one workspace (tbl_AiCustomers.fld_WorkspaceId);
    ///  - every RAG document belongs to a workspace instead of a customer (fld_CustomerId is replaced by
    ///    fld_WorkspaceId, on the chunks too); a document may still be private to one related account;
    ///  - every instruction belongs to a workspace and may additionally be limited to one customer of it
    ///    (fld_CustomerId stays; null now means "every customer of the workspace").
    /// Existing data keeps its isolation: a customer that owns documents gets a workspace of its own
    /// (named after it); every other customer, and every document or instruction that had no customer
    /// (legacy shared data), goes to the "Default" workspace. Customers, API keys, usage and the ledger
    /// are not changed apart from the new column.
    /// </remarks>
    public partial class AddWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) The workspace table and the built-in Default workspace.
            migrationBuilder.CreateTable(
                name: "tbl_AiWorkspaces",
                columns: table => new
                {
                    fld_Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    fld_Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    fld_CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_AiWorkspaces", x => x.fld_Id);
                });

            migrationBuilder.CreateIndex(
                name: "UX_tbl_AiWorkspaces_fld_Name",
                table: "tbl_AiWorkspaces",
                column: "fld_Name",
                unique: true);

            migrationBuilder.Sql(@"
INSERT INTO tbl_AiWorkspaces (fld_Name, fld_Description, fld_CreatedAt)
VALUES (N'Default', N'Default workspace: customers without documents of their own and all data that existed before workspaces.', GETDATE());");

            // 2) Customers: one workspace each. A customer that owns documents keeps them private in a workspace of its own.
            migrationBuilder.AddColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_AiCustomers",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
INSERT INTO tbl_AiWorkspaces (fld_Name, fld_Description, fld_CreatedAt)
SELECT CONCAT(LEFT(c.fld_Name, 170), N' (#', c.fld_Id, N')'), CONCAT(N'migrate:customer:', c.fld_Id), GETDATE()
FROM tbl_AiCustomers c
WHERE EXISTS (SELECT 1 FROM tbl_RagDocuments d WHERE d.fld_CustomerId = c.fld_Id);");

            migrationBuilder.Sql(@"
UPDATE c SET c.fld_WorkspaceId = w.fld_Id
FROM tbl_AiCustomers c
INNER JOIN tbl_AiWorkspaces w ON w.fld_Description = CONCAT(N'migrate:customer:', c.fld_Id);");

            migrationBuilder.Sql(@"
UPDATE tbl_AiCustomers
SET fld_WorkspaceId = (SELECT TOP 1 fld_Id FROM tbl_AiWorkspaces WHERE fld_Name = N'Default')
WHERE fld_WorkspaceId IS NULL;");

            migrationBuilder.Sql(@"
UPDATE tbl_AiWorkspaces
SET fld_Description = N'Created from the customer''s own documents when workspaces were introduced.'
WHERE fld_Description LIKE N'migrate:customer:%';");

            migrationBuilder.AlterColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_AiCustomers",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_AiCustomers_fld_WorkspaceId",
                table: "tbl_AiCustomers",
                column: "fld_WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_AiCustomers_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_AiCustomers",
                column: "fld_WorkspaceId",
                principalTable: "tbl_AiWorkspaces",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);

            // 3) Documents: the workspace of the old owner customer (legacy shared documents -> Default).
            migrationBuilder.AddColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_RagDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE d SET d.fld_WorkspaceId = c.fld_WorkspaceId
FROM tbl_RagDocuments d
INNER JOIN tbl_AiCustomers c ON c.fld_Id = d.fld_CustomerId;");

            migrationBuilder.Sql(@"
UPDATE tbl_RagDocuments
SET fld_WorkspaceId = (SELECT TOP 1 fld_Id FROM tbl_AiWorkspaces WHERE fld_Name = N'Default')
WHERE fld_WorkspaceId IS NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_RagDocuments",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            // The old owner column, its foreign key and its composite index go (each only when present).
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId')
    ALTER TABLE [tbl_RagDocuments] DROP CONSTRAINT [FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId];");

            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId' AND object_id = OBJECT_ID('tbl_RagDocuments'))
    DROP INDEX [IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId] ON [tbl_RagDocuments];");

            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_tbl_RagDocuments_fld_CustomerId' AND object_id = OBJECT_ID('tbl_RagDocuments'))
    DROP INDEX [IX_tbl_RagDocuments_fld_CustomerId] ON [tbl_RagDocuments];");

            migrationBuilder.DropColumn(
                name: "fld_CustomerId",
                table: "tbl_RagDocuments");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_RelatedAccountId",
                table: "tbl_RagDocuments",
                columns: new[] { "fld_WorkspaceId", "fld_RelatedAccountId" });

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagDocuments_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_RagDocuments",
                column: "fld_WorkspaceId",
                principalTable: "tbl_AiWorkspaces",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);

            // 4) Chunks (the vector table) carry a copy of the document's workspace.
            migrationBuilder.AddColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_RagDocumentChunks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(@"
UPDATE c SET c.fld_WorkspaceId = d.fld_WorkspaceId
FROM tbl_RagDocumentChunks c
INNER JOIN tbl_RagDocuments d ON d.fld_Id = c.fld_DocumentId;");

            migrationBuilder.DropColumn(
                name: "fld_CustomerId",
                table: "tbl_RagDocumentChunks");

            // 5) Instructions: a workspace (the customer's, or Default for legacy shared ones); the customer stays optional.
            migrationBuilder.AddColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_RagInstructions",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE i SET i.fld_WorkspaceId = c.fld_WorkspaceId
FROM tbl_RagInstructions i
INNER JOIN tbl_AiCustomers c ON c.fld_Id = i.fld_CustomerId;");

            migrationBuilder.Sql(@"
UPDATE tbl_RagInstructions
SET fld_WorkspaceId = (SELECT TOP 1 fld_Id FROM tbl_AiWorkspaces WHERE fld_Name = N'Default')
WHERE fld_WorkspaceId IS NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "fld_WorkspaceId",
                table: "tbl_RagInstructions",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagInstructions_fld_WorkspaceId",
                table: "tbl_RagInstructions",
                column: "fld_WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagInstructions_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_RagInstructions",
                column: "fld_WorkspaceId",
                principalTable: "tbl_AiWorkspaces",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Instructions: back to customer-or-shared (the workspace-wide ones become shared again).
            migrationBuilder.DropForeignKey(
                name: "FK_tbl_RagInstructions_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_RagInstructions");

            migrationBuilder.DropIndex(
                name: "IX_tbl_RagInstructions_fld_WorkspaceId",
                table: "tbl_RagInstructions");

            migrationBuilder.DropColumn(
                name: "fld_WorkspaceId",
                table: "tbl_RagInstructions");

            // Documents: the owner customer comes back from the related account, or from the workspace
            // when it has exactly one customer; anything else becomes a legacy shared document.
            migrationBuilder.AddColumn<int>(
                name: "fld_CustomerId",
                table: "tbl_RagDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE d SET d.fld_CustomerId = a.fld_CustomerId
FROM tbl_RagDocuments d
INNER JOIN tbl_CustomerRelatedAccounts a ON a.fld_Id = d.fld_RelatedAccountId;");

            migrationBuilder.Sql(@"
UPDATE d SET d.fld_CustomerId = x.fld_Id
FROM tbl_RagDocuments d
INNER JOIN (
    SELECT fld_WorkspaceId, MIN(fld_Id) AS fld_Id
    FROM tbl_AiCustomers
    GROUP BY fld_WorkspaceId
    HAVING COUNT(*) = 1
) x ON x.fld_WorkspaceId = d.fld_WorkspaceId
WHERE d.fld_CustomerId IS NULL;");

            // Chunks: the customer copy, rebuilt from their document.
            migrationBuilder.AddColumn<int>(
                name: "fld_CustomerId",
                table: "tbl_RagDocumentChunks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(@"
UPDATE c SET c.fld_CustomerId = ISNULL(d.fld_CustomerId, 0)
FROM tbl_RagDocumentChunks c
INNER JOIN tbl_RagDocuments d ON d.fld_Id = c.fld_DocumentId;");

            migrationBuilder.DropColumn(
                name: "fld_WorkspaceId",
                table: "tbl_RagDocumentChunks");

            migrationBuilder.DropForeignKey(
                name: "FK_tbl_RagDocuments_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_RagDocuments");

            migrationBuilder.DropIndex(
                name: "IX_tbl_RagDocuments_fld_WorkspaceId_fld_RelatedAccountId",
                table: "tbl_RagDocuments");

            migrationBuilder.DropColumn(
                name: "fld_WorkspaceId",
                table: "tbl_RagDocuments");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId",
                table: "tbl_RagDocuments",
                columns: new[] { "fld_CustomerId", "fld_RelatedAccountId" });

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagDocuments_tbl_AiCustomers_fld_CustomerId",
                table: "tbl_RagDocuments",
                column: "fld_CustomerId",
                principalTable: "tbl_AiCustomers",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Restrict);

            // Customers lose their workspace, then the workspace table goes.
            migrationBuilder.DropForeignKey(
                name: "FK_tbl_AiCustomers_tbl_AiWorkspaces_fld_WorkspaceId",
                table: "tbl_AiCustomers");

            migrationBuilder.DropIndex(
                name: "IX_tbl_AiCustomers_fld_WorkspaceId",
                table: "tbl_AiCustomers");

            migrationBuilder.DropColumn(
                name: "fld_WorkspaceId",
                table: "tbl_AiCustomers");

            migrationBuilder.DropTable(
                name: "tbl_AiWorkspaces");
        }
    }
}
