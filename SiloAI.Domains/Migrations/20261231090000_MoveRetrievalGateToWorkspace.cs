using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Retrieval gate settings move from customers to workspaces. A customer's row moves to its workspace
    /// (the newest wins when several customers share one); the default row is unchanged. Log rows keep the
    /// customer (who was billed) and gain the workspace. Each block does nothing when the column already
    /// exists, so a database created by the earlier, workspace-based copy of AddRagRetrievalGate also upgrades.
    /// </remarks>
    public partial class MoveRetrievalGateToWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH(N'tbl_RagRetrievalGateSettings', N'fld_WorkspaceId') IS NULL
BEGIN
    ALTER TABLE tbl_RagRetrievalGateSettings ADD fld_WorkspaceId int NULL;

    EXEC(N'UPDATE t SET t.fld_WorkspaceId = c.fld_WorkspaceId
          FROM tbl_RagRetrievalGateSettings AS t
          INNER JOIN tbl_AiCustomers AS c ON c.fld_Id = t.fld_CustomerId;');

    EXEC(N'WITH r AS (SELECT ROW_NUMBER() OVER (PARTITION BY fld_WorkspaceId ORDER BY fld_UpdatedAt DESC, fld_Id DESC) AS n
                    FROM tbl_RagRetrievalGateSettings)
          DELETE FROM r WHERE n > 1;');

    ALTER TABLE tbl_RagRetrievalGateSettings DROP CONSTRAINT FK_tbl_RagRetrievalGateSettings_tbl_AiCustomers_fld_CustomerId;
    DROP INDEX UX_tbl_RagRetrievalGateSettings_fld_CustomerId ON tbl_RagRetrievalGateSettings;
    ALTER TABLE tbl_RagRetrievalGateSettings DROP COLUMN fld_CustomerId;

    EXEC(N'CREATE UNIQUE INDEX UX_tbl_RagRetrievalGateSettings_fld_WorkspaceId ON tbl_RagRetrievalGateSettings (fld_WorkspaceId);');

    EXEC(N'ALTER TABLE tbl_RagRetrievalGateSettings ADD CONSTRAINT FK_tbl_RagRetrievalGateSettings_tbl_AiWorkspaces_fld_WorkspaceId
          FOREIGN KEY (fld_WorkspaceId) REFERENCES tbl_AiWorkspaces (fld_Id) ON DELETE CASCADE;');
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH(N'tbl_RagRetrievalGateLogs', N'fld_WorkspaceId') IS NULL
BEGIN
    ALTER TABLE tbl_RagRetrievalGateLogs ADD fld_WorkspaceId int NULL;

    EXEC(N'UPDATE t SET t.fld_WorkspaceId = c.fld_WorkspaceId
          FROM tbl_RagRetrievalGateLogs AS t
          INNER JOIN tbl_AiCustomers AS c ON c.fld_Id = t.fld_CustomerId;');

    EXEC(N'CREATE INDEX IX_tbl_RagRetrievalGateLogs_fld_WorkspaceId ON tbl_RagRetrievalGateLogs (fld_WorkspaceId);');

    EXEC(N'ALTER TABLE tbl_RagRetrievalGateLogs ADD CONSTRAINT FK_tbl_RagRetrievalGateLogs_tbl_AiWorkspaces_fld_WorkspaceId
          FOREIGN KEY (fld_WorkspaceId) REFERENCES tbl_AiWorkspaces (fld_Id) ON DELETE CASCADE;');
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Workspace rows have no customer to return to.
            migrationBuilder.Sql("DELETE FROM tbl_RagRetrievalGateSettings WHERE fld_WorkspaceId IS NOT NULL;");

            migrationBuilder.DropForeignKey(name: "FK_tbl_RagRetrievalGateSettings_tbl_AiWorkspaces_fld_WorkspaceId", table: "tbl_RagRetrievalGateSettings");

            migrationBuilder.DropIndex(name: "UX_tbl_RagRetrievalGateSettings_fld_WorkspaceId", table: "tbl_RagRetrievalGateSettings");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagRetrievalGateSettings");

            migrationBuilder.AddColumn<int>(name: "fld_CustomerId", table: "tbl_RagRetrievalGateSettings", type: "int", nullable: true);

            migrationBuilder.CreateIndex(name: "UX_tbl_RagRetrievalGateSettings_fld_CustomerId", table: "tbl_RagRetrievalGateSettings", column: "fld_CustomerId", unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RagRetrievalGateSettings_tbl_AiCustomers_fld_CustomerId",
                table: "tbl_RagRetrievalGateSettings",
                column: "fld_CustomerId",
                principalTable: "tbl_AiCustomers",
                principalColumn: "fld_Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(name: "FK_tbl_RagRetrievalGateLogs_tbl_AiWorkspaces_fld_WorkspaceId", table: "tbl_RagRetrievalGateLogs");

            migrationBuilder.DropIndex(name: "IX_tbl_RagRetrievalGateLogs_fld_WorkspaceId", table: "tbl_RagRetrievalGateLogs");

            migrationBuilder.DropColumn(name: "fld_WorkspaceId", table: "tbl_RagRetrievalGateLogs");
        }
    }
}
