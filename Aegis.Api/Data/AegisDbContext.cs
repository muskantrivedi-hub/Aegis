
using Aegis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Data;

public class AegisDbContext : DbContext
{
    public AegisDbContext(DbContextOptions<AegisDbContext> options)
        : base(options)
    {
    }

    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<Server> Servers => Set<Server>();
    public DbSet<IncidentActivity> IncidentActivities => Set<IncidentActivity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Defaults so that existing rows receive sensible values when the
        // additive migration adds the new columns.
        modelBuilder.Entity<Incident>()
            .Property(i => i.Source)
            .HasMaxLength(32)
            .HasDefaultValue("Manual");

        modelBuilder.Entity<Incident>()
            .Property(i => i.DetectionKey)
            .HasMaxLength(200);

        modelBuilder.Entity<Incident>()
            .HasIndex(i => i.DetectionKey);

        modelBuilder.Entity<Server>()
            .Property(s => s.Role)
            .HasMaxLength(32)
            .HasDefaultValue("GENERAL");

        modelBuilder.Entity<Server>()
            .Property(s => s.AvailabilityPercent)
            .HasDefaultValue(100.0);

        modelBuilder.Entity<Server>()
            .Property(s => s.HealthStatus)
            .HasMaxLength(16)
            .HasDefaultValue("Healthy");

        modelBuilder.Entity<IncidentActivity>()
            .HasIndex(a => a.IncidentId);

        modelBuilder.Entity<IncidentActivity>()
            .Property(a => a.Action)
            .HasMaxLength(40);

        modelBuilder.Entity<IncidentActivity>()
            .Property(a => a.Actor)
            .HasMaxLength(100);
    }
}
