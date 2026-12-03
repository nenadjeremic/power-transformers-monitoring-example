using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ptm.Api.Migrations
{
    /// <summary>
    /// Stores the voltage in the readings' primary key index (INCLUDE), so the chart query is an index-only scan
    /// instead of reading table pages that are shared with other transformers. Measured on 26 million readings:
    /// the largest chart request went from 825 ms to 54 ms with a cold cache, for 30–40% more index size and no
    /// measurable change in import speed (DESIGN.md).
    /// </summary>
    /// <remarks>
    /// Raw SQL, because EF Core cannot express INCLUDE on a key (Npgsql supports it only on indexes), so the model
    /// snapshot does not know about it. The constraint is rebuilt in one statement, which locks the table while the
    /// index is built: seconds for the sample data, but on a production table it would be done with
    /// CREATE UNIQUE INDEX CONCURRENTLY and a switch of the constraint instead.
    /// </remarks>
    public partial class CoverVoltageInPrimaryKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE voltage_readings
                    DROP CONSTRAINT pk_voltage_readings,
                    ADD CONSTRAINT pk_voltage_readings PRIMARY KEY (transformer_id, timestamp) INCLUDE (voltage);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE voltage_readings
                    DROP CONSTRAINT pk_voltage_readings,
                    ADD CONSTRAINT pk_voltage_readings PRIMARY KEY (transformer_id, timestamp);
                """);
        }
    }
}
