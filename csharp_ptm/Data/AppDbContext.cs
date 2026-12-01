using csharp_ptm.Models;
using Microsoft.EntityFrameworkCore;

namespace csharp_ptm.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PowerTransformer> PowerTransformers => Set<PowerTransformer>();
    public DbSet<VoltageReading> VoltageReadings => Set<VoltageReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PowerTransformer>(e =>
        {
            // Store the enum as text ("Fair"), not as a number, so the data stays readable.
            e.Property(t => t.Health).HasConversion<string>();

            // The natural key from the source data: prevents duplicates on re-import.
            e.HasIndex(t => t.AssetId).IsUnique();
        });

        modelBuilder.Entity<VoltageReading>(e =>
        {
            // One reading per transformer and hour. The key also serves the chart queries:
            // "readings of transformer X between two times".
            e.HasKey(r => new { r.TransformerId, r.Timestamp });

            e.HasOne<PowerTransformer>()
                .WithMany()
                .HasForeignKey(r => r.TransformerId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
