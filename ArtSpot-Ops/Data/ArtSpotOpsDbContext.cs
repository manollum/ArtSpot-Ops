using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Data;

public sealed class ArtSpotOpsDbContext(DbContextOptions<ArtSpotOpsDbContext> options)
    : DbContext(options)
{
    public DbSet<FuncionSnapshot> Funciones => Set<FuncionSnapshot>();
    public DbSet<ReservaSnapshot> Reservas => Set<ReservaSnapshot>();
    public DbSet<RegistroAsistencia> RegistrosAsistencia => Set<RegistroAsistencia>();
    public DbSet<Sincronizacion> Sincronizaciones => Set<Sincronizacion>();
    public DbSet<ArtSpotCache> CacheArtSpot => Set<ArtSpotCache>();
    public DbSet<ObservacionDiaria> ObservacionesDiarias => Set<ObservacionDiaria>();
    public DbSet<UsuarioApp> Usuarios => Set<UsuarioApp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FuncionSnapshot>(entity =>
        {
            entity.ToTable("FuncionSnapshot");
            entity.HasIndex(item => item.ExternalFunctionKey).IsUnique();
            entity.Property(item => item.Fecha).HasColumnType("date");
            entity.Property(item => item.Hora).HasColumnType("time");
        });

        modelBuilder.Entity<ReservaSnapshot>(entity =>
        {
            entity.ToTable("ReservaSnapshot");
            entity.HasIndex(item => item.ExternalReservationId).IsUnique();
            entity.Property(item => item.PrecioTicket).HasPrecision(18, 2);
            entity.HasOne(item => item.FuncionSnapshot)
                .WithMany(item => item.Reservas)
                .HasForeignKey(item => item.FuncionSnapshotId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RegistroAsistencia>(entity =>
        {
            entity.ToTable("RegistroAsistencia");
            entity.HasIndex(item => new { item.FuncionSnapshotId, item.ReservaSnapshotId });
            entity.Property(item => item.ValorTicket).HasPrecision(18, 2);
            entity.Property(item => item.Total).HasPrecision(18, 2);
            entity.Property(item => item.Efectivo).HasPrecision(18, 2);
            entity.Property(item => item.Transferencia).HasPrecision(18, 2);
            entity.HasOne(item => item.FuncionSnapshot)
                .WithMany(item => item.RegistrosAsistencia)
                .HasForeignKey(item => item.FuncionSnapshotId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.ReservaSnapshot)
                .WithMany(item => item.RegistrosAsistencia)
                .HasForeignKey(item => item.ReservaSnapshotId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Sincronizacion>(entity =>
        {
            entity.ToTable("Sincronizacion");
            entity.HasIndex(item => item.Inicio);
        });

        modelBuilder.Entity<ArtSpotCache>(entity =>
        {
            entity.ToTable("ArtSpotCache");
            entity.Property(item => item.Fecha).HasColumnType("date");
            entity.Property(item => item.DatosJson).HasColumnType("nvarchar(max)");
            entity.HasIndex(item => item.Fecha).IsUnique();
        });

        modelBuilder.Entity<ObservacionDiaria>(entity =>
        {
            entity.ToTable("ObservacionDiaria");
            entity.Property(item => item.Fecha).HasColumnType("date");
            entity.HasIndex(item => new { item.Fecha, item.CreadaAt });
            entity.HasIndex(item => item.AutorUsuarioId);
        });

        modelBuilder.Entity<UsuarioApp>(entity =>
        {
            entity.ToTable("UsuarioApp");
            entity.HasIndex(item => item.EmailNormalizado).IsUnique();
        });
    }
}
