
using DuLieuChung.Models;
using Microsoft.EntityFrameworkCore;

namespace QuanLyBuuGui.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Bảng lưu thông tin bưu gửi
    public DbSet<Shipment> Shipments => Set<Shipment>();

    // Bảng lưu lịch sử vận chuyển
    public DbSet<ShipmentEvent> ShipmentEvents => Set<ShipmentEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cấu hình bảng Shipments
        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.ToTable("Shipments");

            entity.HasKey(s => s.Id);

            entity.Property(s => s.TrackingCode)
                .HasMaxLength(50)
                .IsRequired();

            // Mã vận đơn không được trùng
            entity.HasIndex(s => s.TrackingCode)
                .IsUnique();

            entity.Property(s => s.SenderName)
                .HasMaxLength(150)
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

            entity.Property(s => s.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.HasMany(s => s.Events)
                .WithOne(e => e.Shipment)
                .HasForeignKey(e => e.ShipmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Cấu hình bảng ShipmentEvents
        modelBuilder.Entity<ShipmentEvent>(entity =>
        {
            entity.ToTable("ShipmentEvents");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.Property(e => e.Location)
                .HasMaxLength(300)
                .IsRequired();

            entity.Property(e => e.Description)
                .HasMaxLength(1000)
                .IsRequired();
        });
    }
}
