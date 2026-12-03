using Ptm.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ptm.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PowerTransformer> PowerTransformers => Set<PowerTransformer>();
    public DbSet<VoltageReading> VoltageReadings => Set<VoltageReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Trigram indexes, for "name contains" search.
        modelBuilder.HasPostgresExtension("pg_trgm");

        modelBuilder.Entity<PowerTransformer>(e =>
        {
            // Store the enum as text ("Fair"), not as a number, so the data stays readable.
            e.Property(t => t.Health).HasConversion<string>();

            // The natural key from the source data: prevents duplicates on re-import.
            e.HasIndex(t => t.AssetId).IsUnique();

            // Table queries. Sorting by name (the default) reads the first page straight from the index.
            e.HasIndex(t => t.Name);
            e.HasIndex(t => t.Region);

            // Search with ILIKE '%term%': a B-tree cannot serve a leading wildcard, a trigram index can.
            e.HasIndex(t => t.Name, "NameTrigram")
                .HasDatabaseName("ix_power_transformers_name_trgm")
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");
        });

        modelBuilder.Entity<VoltageReading>(e =>
        {
            // One reading per transformer and hour. The key also serves the chart queries:
            // "readings of transformer X between two times". In the database the key also stores the voltage
            // (INCLUDE), so those queries never read the table; EF Core cannot express that, so it is set in the
            // CoverVoltageInPrimaryKey migration. A future migration that rebuilds this key must keep INCLUDE.
            e.HasKey(r => new { r.TransformerId, r.Timestamp });

            e.HasOne<PowerTransformer>()
                .WithMany()
                .HasForeignKey(r => r.TransformerId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
