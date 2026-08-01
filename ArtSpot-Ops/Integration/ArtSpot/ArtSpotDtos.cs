using System.Globalization;
using System.Text.Json.Serialization;

namespace ArtSpot_Ops.Integration.ArtSpot;

public sealed class ArtSpotCalendarEventDto
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; init; } = string.Empty;
    [JsonPropertyName("allDay")] public bool AllDay { get; init; }
    [JsonPropertyName("start")] public string StartRaw { get; init; } = string.Empty;
    [JsonPropertyName("end")] public string EndRaw { get; init; } = string.Empty;
    [JsonPropertyName("url")] public string Url { get; init; } = string.Empty;
    [JsonPropertyName("backgroundColor")] public string BackgroundColor { get; init; } = string.Empty;
    [JsonPropertyName("textColor")] public string? TextColor { get; init; }
    [JsonPropertyName("borderColor")] public string? BorderColor { get; init; }

    public DateTime? StartLocal => DateTime.TryParseExact(
        StartRaw,
        "yyyy-MM-dd HH:mm",
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out var parsed) ? parsed : null;
}

public sealed class ArtSpotReservationDetailDto
{
    public string ExternalReservationId { get; init; } = string.Empty;
    public string? Colegio { get; init; }
    public string? Sala { get; init; }
    public string? ExternalColegioId { get; init; }
    public string? ExternalSalaId { get; init; }
    public string? ObservacionesColegio { get; init; }
    public string? ObservacionesSala { get; init; }
    public string? ObservacionesBoleteria { get; init; }
    public string? ObservacionesAcomodacion { get; init; }
    public int? CapacidadMaxima { get; init; }
    public int? TicketsEsperados { get; init; }
    public decimal? PrecioTicket { get; init; }
    public decimal? TotalEsperado { get; init; }
    public int? TicketsEspeciales { get; init; }
    public decimal? PrecioEspecial { get; init; }
    public decimal? TotalEspecial { get; init; }
    public int? TicketsReales { get; init; }
    public decimal? PrecioReal { get; init; }
    public decimal? TotalReal { get; init; }
    public bool? Confirmado { get; init; }
    public bool? SinCosto { get; init; }
    public string RawHtmlHash { get; init; } = string.Empty;
    public DateTimeOffset FetchedAtUtc { get; init; }
    public IReadOnlyDictionary<string, string> RawFields { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed record PaymentExpectation(
    bool AcceptsCash,
    bool AcceptsTransfer,
    string Confidence,
    string SourceText);

public sealed record ColegioAsignadoExterno(
    string ExternalReservationId,
    string Nombre,
    int AlumnosEsperados,
    decimal? ValorTicket,
    string? Contacto,
    bool AceptaEfectivo,
    bool AceptaTransferencia,
    string? Observaciones,
    string? IndicacionesEspeciales,
    string? InformacionTeatro,
    bool Confirmado);

public sealed record FuncionExterna(
    string IdInternoCalculado,
    DateOnly Fecha,
    TimeOnly Hora,
    string Sala,
    string ExternalSalaId,
    decimal? ValorTicketUnico,
    bool TienePreciosVariables,
    int? Capacidad,
    IReadOnlyList<ColegioAsignadoExterno> Colegios,
    int AlumnosEsperadosTotales,
    DateTimeOffset UltimaSincronizacion,
    IReadOnlyList<string> Advertencias);
