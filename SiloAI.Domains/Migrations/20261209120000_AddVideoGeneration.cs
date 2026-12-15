using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Video generation:
    ///  - tbl_AiModels: the capability flags a video model declares (accepts a source video, produces a
    ///    video), the durations and sizes it offers and its price per generated second;
    ///  - tbl_UsageRecords.fld_VideoSeconds: seconds of video billed by a call;
    ///  - tbl_VideoGenerationJobs: one row per request (rendering takes minutes, so requests are jobs that
    ///    a background worker sends to the provider, polls, stores and bills).
    /// Existing rows get the neutral defaults (no video support, price 0, 0 seconds).
    /// </remarks>
    public partial class AddVideoGeneration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "fld_PricePerVideoSecondUsd",
                table: "tbl_AiModels",
                type: "decimal(18,8)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "fld_SupportsVideoInput",
                table: "tbl_AiModels",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "fld_SupportsVideoOutput",
                table: "tbl_AiModels",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "fld_VideoDurations",
                table: "tbl_AiModels",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fld_VideoSizes",
                table: "tbl_AiModels",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "fld_VideoSeconds",
                table: "tbl_UsageRecords",
                type: "decimal(18,3)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "tbl_VideoGenerationJobs",
                columns: table => new
                {
                    fld_Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fld_CustomerId = table.Column<int>(type: "int", nullable: true),
                    fld_OwnerKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_AiModelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fld_ModelIdentifier = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    fld_Prompt = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    fld_Seconds = table.Column<int>(type: "int", nullable: false),
                    fld_Size = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    fld_Status = table.Column<int>(type: "int", nullable: false),
                    fld_Progress = table.Column<int>(type: "int", nullable: false),
                    fld_ProviderVideoId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    fld_SourceJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    fld_SourceProviderVideoId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    fld_InputImageFile = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    fld_InputImageContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    fld_InputVideoFile = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    fld_InputVideoContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    fld_OutputFile = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    fld_OutputContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    fld_OutputBytes = table.Column<long>(type: "bigint", nullable: true),
                    fld_ActualSeconds = table.Column<decimal>(type: "decimal(18,3)", nullable: true),
                    fld_Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    fld_CostUsd = table.Column<decimal>(type: "decimal(18,8)", nullable: true),
                    fld_ChargeToman = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    fld_RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    fld_PollFailures = table.Column<int>(type: "int", nullable: false),
                    fld_CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    fld_UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    fld_CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_VideoGenerationJobs", x => x.fld_Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_VideoGenerationJobs_fld_CustomerId_fld_CreatedAt",
                table: "tbl_VideoGenerationJobs",
                columns: new[] { "fld_CustomerId", "fld_CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_VideoGenerationJobs_fld_Status",
                table: "tbl_VideoGenerationJobs",
                column: "fld_Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tbl_VideoGenerationJobs");

            migrationBuilder.DropColumn(
                name: "fld_VideoSeconds",
                table: "tbl_UsageRecords");

            migrationBuilder.DropColumn(
                name: "fld_VideoSizes",
                table: "tbl_AiModels");

            migrationBuilder.DropColumn(
                name: "fld_VideoDurations",
                table: "tbl_AiModels");

            migrationBuilder.DropColumn(
                name: "fld_SupportsVideoOutput",
                table: "tbl_AiModels");

            migrationBuilder.DropColumn(
                name: "fld_SupportsVideoInput",
                table: "tbl_AiModels");

            migrationBuilder.DropColumn(
                name: "fld_PricePerVideoSecondUsd",
                table: "tbl_AiModels");
        }
    }
}
