namespace ArtSpot_Ops.Integration.ArtSpot;

public sealed class ArtSpotOptions
{
    public const string SectionName = "ArtSpot";

    public bool Enabled { get; init; }
    public string BaseUrl { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string CalendarPath { get; init; } = "/Reserva/reservafuncion/GetCalendarInfo";
    public string DetailPathTemplate { get; init; } = "/Reserva/reservafuncion/Cierre/{0}";
    public int RequestTimeoutSeconds { get; init; } = 30;
    public int MaxConcurrentDetailRequests { get; init; } = 3;
    public int CacheMinutes { get; init; } = 5;
    public bool WritebackEnabled { get; init; }
}
