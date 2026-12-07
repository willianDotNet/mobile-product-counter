using CounterApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CounterApi.Data;

public sealed class CounterDbContext(DbContextOptions<CounterDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProcessedCountEvent> ProcessedCountEvents => Set<ProcessedCountEvent>();
    public DbSet<CountConflict> CountConflicts => Set<CountConflict>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.Sku).IsUnique();
            entity.HasIndex(p => p.Barcode).IsUnique();
            entity.Property(p => p.Sku).HasMaxLength(64).IsRequired();
            entity.Property(p => p.Barcode).HasMaxLength(64).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.Property(p => p.Category).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Unit).HasMaxLength(16).IsRequired();
            entity.Property(p => p.LastCountedBy).HasMaxLength(128);
        });

        modelBuilder.Entity<ProcessedCountEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ClientEventId).IsUnique();
            entity.Property(e => e.ClientEventId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.Sku).HasMaxLength(64).IsRequired();
            entity.Property(e => e.DeviceId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.OperatorId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.ResultStatus).HasMaxLength(32).IsRequired();
            entity.Property(e => e.Location).HasMaxLength(128);
            entity.Property(e => e.Notes).HasMaxLength(500);
        });

        modelBuilder.Entity<CountConflict>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.Status);
            entity.HasIndex(c => c.Sku);
            entity.Property(c => c.Sku).HasMaxLength(64).IsRequired();
            entity.Property(c => c.ProductName).HasMaxLength(200).IsRequired();
            entity.Property(c => c.ExistingOperator).HasMaxLength(128).IsRequired();
            entity.Property(c => c.IncomingOperator).HasMaxLength(128).IsRequired();
            entity.Property(c => c.ClientEventId).HasMaxLength(128).IsRequired();
            entity.Property(c => c.Reason).HasMaxLength(64).IsRequired();
            entity.Property(c => c.Status).HasMaxLength(32).IsRequired();
            entity.Property(c => c.Resolution).HasMaxLength(32);
            entity.Property(c => c.ResolvedBy).HasMaxLength(128);
            entity.Property(c => c.ResolutionNote).HasMaxLength(500);
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => a.Timestamp);
            entity.HasIndex(a => a.Sku);
            entity.Property(a => a.Action).HasMaxLength(64).IsRequired();
            entity.Property(a => a.Sku).HasMaxLength(64).IsRequired();
            entity.Property(a => a.OperatorId).HasMaxLength(128).IsRequired();
            entity.Property(a => a.OperatorRole).HasMaxLength(64).IsRequired();
            entity.Property(a => a.DeviceId).HasMaxLength(128);
            entity.Property(a => a.ClientEventId).HasMaxLength(128);
            entity.Property(a => a.Details).HasMaxLength(1000).IsRequired();
        });
    }
}
