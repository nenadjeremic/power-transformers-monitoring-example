using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ptm.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTransformerTableIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "ix_power_transformers_name",
                table: "power_transformers",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "ix_power_transformers_name_trgm",
                table: "power_transformers",
                column: "name")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_power_transformers_region",
                table: "power_transformers",
                column: "region");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_power_transformers_name",
                table: "power_transformers");

            migrationBuilder.DropIndex(
                name: "ix_power_transformers_name_trgm",
                table: "power_transformers");

            migrationBuilder.DropIndex(
                name: "ix_power_transformers_region",
                table: "power_transformers");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
