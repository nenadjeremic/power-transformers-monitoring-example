using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace csharp_ptm.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetIdAndNullableRegion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "region",
                table: "power_transformers",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<int>(
                name: "asset_id",
                table: "power_transformers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_power_transformers_asset_id",
                table: "power_transformers",
                column: "asset_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_power_transformers_asset_id",
                table: "power_transformers");

            migrationBuilder.DropColumn(
                name: "asset_id",
                table: "power_transformers");

            migrationBuilder.AlterColumn<string>(
                name: "region",
                table: "power_transformers",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
