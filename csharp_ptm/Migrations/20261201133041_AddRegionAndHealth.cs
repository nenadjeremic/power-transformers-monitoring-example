using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace csharp_ptm.Migrations
{
    /// <inheritdoc />
    public partial class AddRegionAndHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "health",
                table: "power_transformers",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "region",
                table: "power_transformers",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "health",
                table: "power_transformers");

            migrationBuilder.DropColumn(
                name: "region",
                table: "power_transformers");
        }
    }
}
