using ArtSpot_Ops.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotSyncService
{
    bool LastResultWasPersistentCache { get; }
    Task<IReadOnlyList<FuncionExterna>> GetFunctionsForDateAsync(
        DateOnly date,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FuncionExterna>> RefreshFunctionsForDateAsync(
        DateOnly date,
        CancellationToken cancellationToken = default);
}

public sealed class ArtSpotSyncService(
    IArtSpotCalendarClient calendarClient,
    IArtSpotReservationClient reservationClient,
    IArtSpotDetailParser detailParser,
    IPaymentExpectationParser paymentParser,
    IMemoryCache cache,
    ArtSpotOpsDbContext db,
    IArtSpotRefreshQueue refreshQueue,
    IOptions<ArtSpotOptions> options,
    ILogger<ArtSpotSyncService> logger) : IArtSpotSyncService
{
    private static readonly SemaphoreSlim SyncLock = new(1, 1);
    public bool LastResultWasPersistentCache { get; private set; }

    public async Task<IReadOnlyList<FuncionExterna>> GetFunctionsForDateAsync(
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"artspot-functions:{date:yyyy-MM-dd}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<FuncionExterna>? cached) && cached is not null)
        {
            return cached;
        }

        var persistentCache = await db.CacheArtSpot.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Fecha == date, cancellationToken);
        if (persistentCache is not null)
        {
            try
            {
                var stored = JsonSerializer.Deserialize<List<FuncionExterna>>(persistentCache.DatosJson);
                if (stored is not null)
                {
                    LastResultWasPersistentCache = true;
                    cache.Set(cacheKey, stored, TimeSpan.FromMinutes(options.Value.CacheMinutes));
                    refreshQueue.Enqueue(date);
                    logger.LogInformation(
                        "Se usó la caché persistente de ArtSpot para {Date}; se actualizará en segundo plano.",
                        date);
                    return stored;
                }
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "La caché persistente de ArtSpot no pudo interpretarse.");
            }
        }

        return await RefreshFunctionsForDateAsync(date, cancellationToken);
    }

    public async Task<IReadOnlyList<FuncionExterna>> RefreshFunctionsForDateAsync(
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        LastResultWasPersistentCache = false;
        var cacheKey = $"artspot-functions:{date:yyyy-MM-dd}";

        await SyncLock.WaitAsync(cancellationToken);
        try
        {
            var events = (await calendarClient.GetEventsAsync(date, date.AddDays(1), cancellationToken))
                .Where(item => item.StartLocal is not null &&
                               DateOnly.FromDateTime(item.StartLocal.Value) == date)
                .ToList();

            var details = new ConcurrentBag<ReservationWithDetail>();
            await Parallel.ForEachAsync(
                events,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = options.Value.MaxConcurrentDetailRequests,
                    CancellationToken = cancellationToken
                },
                async (calendarEvent, token) =>
                {
                    try
                    {
                        var html = await reservationClient.GetDetailHtmlAsync(calendarEvent.Id, token);
                        var detail = await detailParser.ParseAsync(calendarEvent.Id, html, token);
                        details.Add(new ReservationWithDetail(calendarEvent, detail, null));
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        logger.LogWarning(
                            exception,
                            "No se pudo procesar la reserva externa {ExternalReservationId}.",
                            calendarEvent.Id);
                        details.Add(new ReservationWithDetail(
                            calendarEvent,
                            null,
                            "No se pudo consultar o interpretar el detalle."));
                    }
                });

            var functions = details
                .GroupBy(item => CreateGroupKey(item))
                .Select(group => CreateFunction(group.Key, group.ToList()))
                .OrderBy(item => item.Hora)
                .ThenBy(item => item.Sala)
                .ToList();

            cache.Set(
                cacheKey,
                functions,
                TimeSpan.FromMinutes(options.Value.CacheMinutes));

            var persistentCache = await db.CacheArtSpot
                .FirstOrDefaultAsync(item => item.Fecha == date, cancellationToken);
            if (persistentCache is null)
            {
                persistentCache = new ArtSpotCache { Fecha = date };
                db.CacheArtSpot.Add(persistentCache);
            }
            persistentCache.DatosJson = JsonSerializer.Serialize(functions);
            persistentCache.ActualizadoAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return functions;
        }
        finally
        {
            SyncLock.Release();
        }
    }

    private static FunctionGroupKey CreateGroupKey(ReservationWithDetail item)
    {
        var start = item.Event.StartLocal!.Value;
        var roomId = item.Detail?.ExternalSalaId;
        if (string.IsNullOrWhiteSpace(roomId))
        {
            roomId = $"sin-sala:{item.Event.Id}";
        }

        return new FunctionGroupKey(
            DateOnly.FromDateTime(start),
            TimeOnly.FromDateTime(start),
            roomId.Trim());
    }

    private FuncionExterna CreateFunction(
        FunctionGroupKey key,
        IReadOnlyList<ReservationWithDetail> reservations)
    {
        var warnings = reservations
            .Where(item => item.Warning is not null)
            .Select(item => $"Reserva {item.Event.Id}: {item.Warning}")
            .ToList();
        if (key.ExternalSalaId.StartsWith("sin-sala:", StringComparison.Ordinal))
        {
            warnings.Add("No se identificó la sala; la reserva se mantuvo en un grupo independiente.");
        }

        var schools = reservations.Select(item =>
        {
            var payment = paymentParser.Parse(item.Detail?.ObservacionesBoleteria);
            return new ColegioAsignadoExterno(
                item.Event.Id,
                item.Event.Title,
                item.Detail?.TicketsEsperados ?? 0,
                item.Detail?.PrecioTicket,
                null,
                payment.AcceptsCash,
                payment.AcceptsTransfer,
                item.Detail?.ObservacionesBoleteria,
                item.Detail?.ObservacionesAcomodacion,
                item.Detail?.ObservacionesSala,
                item.Detail?.Confirmado ?? false);
        }).OrderBy(item => item.Nombre).ToList();

        var prices = schools
            .Where(item => item.ValorTicket.HasValue)
            .Select(item => item.ValorTicket!.Value)
            .Distinct()
            .ToList();
        var capacities = reservations
            .Select(item => item.Detail?.CapacidadMaxima)
            .Where(value => value.HasValue && value.Value > 0)
            .Select(value => value!.Value)
            .Distinct()
            .ToList();
        if (capacities.Count > 1)
        {
            warnings.Add("Las reservas de la función informan capacidades diferentes.");
        }

        var roomLabel = key.ExternalSalaId.StartsWith("sin-sala:", StringComparison.Ordinal)
            ? "Sala sin identificar"
            : $"Sala {key.ExternalSalaId}";
        return new FuncionExterna(
            CalculateFunctionId(key),
            key.Fecha,
            key.Hora,
            roomLabel,
            key.ExternalSalaId,
            prices.Count == 1 ? prices[0] : null,
            prices.Count > 1,
            capacities.Count > 0 ? capacities[0] : null,
            schools,
            schools.Sum(item => item.AlumnosEsperados),
            DateTimeOffset.UtcNow,
            warnings);
    }

    private static string CalculateFunctionId(FunctionGroupKey key)
    {
        var value = $"{key.Fecha:yyyy-MM-dd}|{key.Hora:HH:mm}|{key.ExternalSalaId.ToUpperInvariant()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..16];
    }

    private sealed record ReservationWithDetail(
        ArtSpotCalendarEventDto Event,
        ArtSpotReservationDetailDto? Detail,
        string? Warning);

    private sealed record FunctionGroupKey(
        DateOnly Fecha,
        TimeOnly Hora,
        string ExternalSalaId);
}
