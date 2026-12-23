using DuLieuChung.Models;
using Microsoft.EntityFrameworkCore;

namespace QuanLyBuuGui.Api.Data;

public sealed class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentEvent> ShipmentEvents => Set<ShipmentEvent>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.ToTable("Shipments");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.TrackingCode)
                .HasMaxLength(50)
                .IsRequired();

            entity.HasIndex(s => s.TrackingCode)
                .IsUnique();

            entity.HasIndex(s => s.Status);
            entity.HasIndex(s => s.CreatedAt);
            entity.HasIndex(s => s.ReceiverPhone);

            entity.Property(s => s.SenderName)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(s => s.SenderPhone)
                .HasMaxLength(20)
                .HasDefaultValue(string.Empty)
                .IsRequired();

            entity.Property(s => s.ReceiverName)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(s => s.ReceiverPhone)
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(s => s.OriginAddress)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(s => s.DestinationAddress)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(s => s.WeightKg)
                .HasPrecision(10, 2)
                .HasDefaultValue(0.5m);

            entity.Property(s => s.ShippingFee)
                .HasPrecision(14, 2)
                .HasDefaultValue(20_000m);

            entity.Property(s => s.IsExpress)
                .HasDefaultValue(false);

            entity.Property(s => s.Note)
                .HasMaxLength(500);

            entity.Property(s => s.Status)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.HasMany(s => s.Events)
                .WithOne(e => e.Shipment)
                .HasForeignKey(e => e.ShipmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShipmentEvent>(entity =>
        {
            entity.ToTable("ShipmentEvents");
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => new { e.ShipmentId, e.Timestamp });

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(e => e.Location)
                .HasMaxLength(300)
                .IsRequired();

            entity.Property(e => e.Description)
                .HasMaxLength(1000)
                .IsRequired();

            entity.Property(e => e.CreatedBy)
                .HasMaxLength(100);
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("AppUsers");
            entity.HasKey(u => u.Id);

            entity.Property(u => u.Username)
                .HasMaxLength(100)
                .IsRequired();

            entity.HasIndex(u => u.Username)
                .IsUnique();

            entity.Property(u => u.FullName)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(u => u.Email)
                .HasMaxLength(200)
                .IsRequired();

            entity.HasIndex(u => u.Email)
                .IsUnique();

            entity.Property(u => u.PasswordHash)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(u => u.Role)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(u => u.IsActive)
                .HasDefaultValue(true);
        });
    }
}
