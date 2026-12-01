using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace csharp_ptm.Migrations
{
    /// <inheritdoc />
    public partial class AddVoltageReadings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "voltage_readings",
                columns: table => new
                {
                    transformer_id = table.Column<int>(type: "integer", nullable: false),
                    timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    voltage = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_voltage_readings", x => new { x.transformer_id, x.timestamp });
                    table.ForeignKey(
                        name: "fk_voltage_readings_power_transformers_transformer_id",
                        column: x => x.transformer_id,
                        principalTable: "power_transformers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "voltage_readings");
        }
    }
}
