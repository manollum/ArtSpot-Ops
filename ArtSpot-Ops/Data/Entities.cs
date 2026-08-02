using System.ComponentModel.DataAnnotations;

namespace ArtSpot_Ops.Data;

public sealed class FuncionSnapshot
{
    public long Id { get; set; }

    [MaxLength(64)]
    public string ExternalFunctionKey { get; set; } = string.Empty;

    public DateOnly Fecha { get; set; }
    public TimeOnly Hora { get; set; }

    [MaxLength(200)]
    public string Sala { get; set; } = string.Empty;

    [MaxLength(64)]
    public string ExternalSalaId { get; set; } = string.Empty;

    public int? CapacidadImportada { get; set; }
    public int? CapacidadOperativa { get; set; }
    public bool CapacidadModificadaManualmente { get; set; }

    [MaxLength(500)]
    public string? MotivoCambioCapacidad { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset LastSyncedAt { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];

    public ICollection<ReservaSnapshot> Reservas { get; set; } = [];
    public ICollection<RegistroAsistencia> RegistrosAsistencia { get; set; } = [];
}

public sealed class ReservaSnapshot
{
    public long Id { get; set; }

    [MaxLength(64)]
    public string ExternalReservationId { get; set; } = string.Empty;

    public long FuncionSnapshotId { get; set; }
    public FuncionSnapshot FuncionSnapshot { get; set; } = null!;

    [MaxLength(300)]
    public string Colegio { get; set; } = string.Empty;

    public int AlumnosEsperados { get; set; }
    public decimal? PrecioTicket { get; set; }
    public bool Confirmado { get; set; }

    [MaxLength(1000)]
    public string? ObservacionesResumen { get; set; }

    [MaxLength(64)]
    public string ExternalDataHash { get; set; } = string.Empty;

    public bool Activa { get; set; } = true;
    public DateTimeOffset LastSyncedAt { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];

    public ICollection<RegistroAsistencia> RegistrosAsistencia { get; set; } = [];
}

public sealed class RegistroAsistencia
{
    public long Id { get; set; }

    public long FuncionSnapshotId { get; set; }
    public FuncionSnapshot FuncionSnapshot { get; set; } = null!;

    public long? ReservaSnapshotId { get; set; }
    public ReservaSnapshot? ReservaSnapshot { get; set; }

    [MaxLength(300)]
    public string NombreColegio { get; set; } = string.Empty;

    public bool EsInesperado { get; set; }
    public int AlumnosPresentes { get; set; }
    public int AlumnosEsperados { get; set; }
    public decimal ValorTicket { get; set; }
    public decimal Total { get; set; }
    public decimal Efectivo { get; set; }
    public decimal Transferencia { get; set; }
    public bool AceptaEfectivo { get; set; }
    public bool AceptaTransferencia { get; set; }
    public bool SobreventaAutorizada { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}

public sealed class Sincronizacion
{
    public long Id { get; set; }
    public DateTimeOffset Inicio { get; set; }
    public DateTimeOffset? Fin { get; set; }
    public bool Exitosa { get; set; }
    public int EventosRecibidos { get; set; }
    public int ReservasProcesadas { get; set; }
    public int ReservasConError { get; set; }

    [MaxLength(1000)]
    public string? MensajeResumen { get; set; }
}

public sealed class ArtSpotCache
{
    public long Id { get; set; }
    public DateOnly Fecha { get; set; }
    public string DatosJson { get; set; } = string.Empty;
    public DateTimeOffset ActualizadoAt { get; set; }
}

public sealed class ObservacionDiaria
{
    public long Id { get; set; }
    public DateOnly Fecha { get; set; }
    public long? AutorUsuarioId { get; set; }

    [MaxLength(120)]
    public string NombreEncargado { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Texto { get; set; } = string.Empty;

    public DateTimeOffset CreadaAt { get; set; }
}

public sealed class UsuarioApp
{
    public long Id { get; set; }

    [MaxLength(160)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(160)]
    public string EmailNormalizado { get; set; } = string.Empty;

    [MaxLength(500)]
    public string PasswordHash { get; set; } = string.Empty;

    [MaxLength(120)]
    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
    public bool EsAdministrador { get; set; }
    public DateTimeOffset CreadoAt { get; set; }
    public DateTimeOffset? UltimoAccesoAt { get; set; }
}
