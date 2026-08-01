namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IBuenosAiresClock
{
    DateTimeOffset GetLocalNow();
    DateOnly GetLocalDate();
}

public sealed class BuenosAiresClock(TimeProvider timeProvider) : IBuenosAiresClock
{
    private static readonly TimeZoneInfo Zone = ResolveZone();

    public BuenosAiresClock() : this(TimeProvider.System)
    {
    }

    public DateTimeOffset GetLocalNow() =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Zone);

    public DateOnly GetLocalDate() => DateOnly.FromDateTime(GetLocalNow().DateTime);

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "Argentina Standard Time", "America/Argentina/Buenos_Aires" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                // Se intenta la identificación alternativa.
            }
        }

        throw new TimeZoneNotFoundException("No se encontró la zona horaria de Buenos Aires.");
    }
}
