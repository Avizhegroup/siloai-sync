using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Pre-retrieval gate of RAG chat: its settings (default row plus per-customer rows), one log row per
    /// evaluation, and tbl_AiChatSessions.fld_LastExchange as context for follow-up questions.
    /// No settings row is seeded, so the gate stays off and chat behaves as before until an admin enables it.
    /// </remarks>
    public partial class AddRagRetrievalGate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "fld_LastExchange",
                table: "tbl_AiChatSessions",
                type: "nvarchar(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tbl_RagRetrievalGateSettings",
                columns: table => new
                {
                    fld_Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    fld_CustomerId = table.Column<int>(type: "int", nullable: true),
                    fld_IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    fld_SkipThreshold = table.Column<double>(type: "float", nullable: false),
                    fld_KnowledgeScope = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    fld_UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_RagRetrievalGateSettings", x => x.fld_Id);
                    table.ForeignKey(
                        name: "FK_tbl_RagRetrievalGateSettings_tbl_AiCustomers_fld_CustomerId",
                        column: x => x.fld_CustomerId,
                        principalTable: "tbl_AiCustomers",
                        principalColumn: "fld_Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tbl_RagRetrievalGateLogs",
                columns: table => new
                {
                    fld_Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fld_CustomerId = table.Column<int>(type: "int", nullable: true),
                    fld_ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    fld_Score = table.Column<double>(type: "float", nullable: true),
                    fld_Threshold = table.Column<double>(type: "float", nullable: false),
                    fld_Outcome = table.Column<int>(type: "int", nullable: false),
                    fld_DurationMs = table.Column<int>(type: "int", nullable: false),
                    fld_ChargeToman = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    fld_CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_RagRetrievalGateLogs", x => x.fld_Id);
                    table.ForeignKey(
                        name: "FK_tbl_RagRetrievalGateLogs_tbl_AiCustomers_fld_CustomerId",
                        column: x => x.fld_CustomerId,
                        principalTable: "tbl_AiCustomers",
                        principalColumn: "fld_Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_tbl_RagRetrievalGateSettings_fld_CustomerId",
                table: "tbl_RagRetrievalGateSettings",
                column: "fld_CustomerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagRetrievalGateLogs_fld_CustomerId",
                table: "tbl_RagRetrievalGateLogs",
                column: "fld_CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RagRetrievalGateLogs_fld_CreatedAt",
                table: "tbl_RagRetrievalGateLogs",
                column: "fld_CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "tbl_RagRetrievalGateLogs");

            migrationBuilder.DropTable(name: "tbl_RagRetrievalGateSettings");

            migrationBuilder.DropColumn(
                name: "fld_LastExchange",
                table: "tbl_AiChatSessions");
        }
    }
}
