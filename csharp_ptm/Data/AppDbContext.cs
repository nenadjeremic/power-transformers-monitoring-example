using csharp_ptm.Models;
using Microsoft.EntityFrameworkCore;

namespace csharp_ptm.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PowerTransformer> PowerTransformers => Set<PowerTransformer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PowerTransformer>(e =>
        {
            // Store the enum as text ("Fair"), not as a number, so the data stays readable.
            e.Property(t => t.Health).HasConversion<string>();
        });
    }
}
