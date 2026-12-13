using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiloAI.Domains.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// A video model can price each resolution separately (for example 480p = 0.02 and 1080p = 0.14 USD
    /// per second): tbl_AiModels.fld_VideoPrices holds "480p=0.02,1080p=0.14". Existing models have no
    /// entry (null), so every size keeps costing the model's single per-second price.
    /// </remarks>
    public partial class AddVideoResolutionPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "fld_VideoPrices",
                table: "tbl_AiModels",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fld_VideoPrices",
                table: "tbl_AiModels");
        }
    }
}
