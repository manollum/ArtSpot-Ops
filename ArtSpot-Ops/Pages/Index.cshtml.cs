using ArtSpot_Ops.Integration.ArtSpot;
using ArtSpot_Ops.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ArtSpot_Ops.Pages;

public sealed class IndexModel(
    IArtSpotSyncService syncService,
    IArtSpotWritebackService writebackService,
    ArtSpotOpsDbContext db,
    IBuenosAiresClock clock,
    IOptions<ArtSpotOptions> options,
    ILogger<IndexModel> logger) : PageModel
{
    public DateOnly SelectedDate { get; private set; }
    public DateOnly Today { get; private set; }
    public string? ExternalDataJson { get; private set; }
    public string? IntegrationMessage { get; private set; }
    public bool SyncRequested { get; private set; }
    public bool SyncSucceeded { get; private set; }
    public bool UsingExternalData => ExternalDataJson is not null;

    public async Task OnGetAsync(DateOnly? fecha, bool sincronizar, CancellationToken cancellationToken)
    {
        var today = clock.GetLocalDate();
        SyncRequested = sincronizar;
        Today = today;
        SelectedDate = fecha is not null && fecha.Value >= today ? fecha.Value : today;

        if (!options.Value.Enabled)
        {
            IntegrationMessage = "Vista de demostración: la integración ArtSpot está deshabilitada.";
            return;
        }

        try
        {
            var functions = sincronizar
                ? await syncService.RefreshFunctionsForDateAsync(SelectedDate, cancellationToken)
                : await syncService.GetFunctionsForDateAsync(SelectedDate, cancellationToken);
            SyncSucceeded = sincronizar;
            var payload = new
            {
                source = "ArtSpot",
                date = SelectedDate.ToString("yyyy-MM-dd"),
                functions = functions.Select((function, index) => new
                {
                    id = function.IdInternoCalculado,
                    label = $"{index + 1}.ª función · {function.Hora:HH\\:mm}",
                    time = function.Hora.ToString("HH:mm"),
                    room = function.Sala,
                    planned = function.AlumnosEsperadosTotales,
                    ticket = function.ValorTicketUnico,
                    variablePrices = function.TienePreciosVariables,
                    schools = function.Colegios.Select(school => new
                    {
                        id = school.ExternalReservationId,
                        name = school.Nombre,
                        estimated = school.AlumnosEsperados,
                        cash = school.AceptaEfectivo,
                        transfer = school.AceptaTransferencia,
                        ticket = school.ValorTicket,
                        ticketOfficeNotes = school.Observaciones,
                        specialInstructions = school.IndicacionesEspeciales,
                        theaterInformation = school.InformacionTeatro,
                        confirmed = school.Confirmado
                    })
                })
            };
            ExternalDataJson = JsonSerializer.Serialize(payload);
            IntegrationMessage = functions.Count == 0
                ? "No se registran funciones para este día."
                : sincronizar
                    ? $"Sincronización completa: {functions.Count} función(es) actualizada(s) desde ArtSpot."
                : syncService.LastResultWasPersistentCache
                    ? $"Mostrando los últimos datos disponibles ({functions.Count} función(es)). Actualizando ArtSpot en segundo plano."
                    : $"Datos de ArtSpot sincronizados: {functions.Count} función(es).";
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "No se pudieron cargar funciones externas para {SelectedDate}.", SelectedDate);
            IntegrationMessage = "No se pudo consultar ArtSpot. Se muestran datos de demostración.";
        }
    }

    public async Task<IActionResult> OnGetRegistrosAsync(string funcionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(funcionId)) return BadRequest();

        var records = await db.RegistrosAsistencia.AsNoTracking()
            .Where(x => x.FuncionSnapshot.ExternalFunctionKey == funcionId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new
            {
                id = x.Id,
                schoolId = x.ReservaSnapshot != null ? x.ReservaSnapshot.ExternalReservationId : "unexpected",
                name = x.NombreColegio,
                students = x.AlumnosPresentes,
                expected = x.AlumnosEsperados,
                ticket = x.ValorTicket,
                cash = x.AceptaEfectivo,
                transfer = x.AceptaTransferencia,
                cashAmount = x.Efectivo
            }).ToListAsync(cancellationToken);
        return new JsonResult(records);
    }

    public async Task<IActionResult> OnGetEfectivoDiaAsync(
        DateOnly fecha, CancellationToken cancellationToken)
    {
        var summary = await db.RegistrosAsistencia.AsNoTracking()
            .Where(x => x.FuncionSnapshot.Fecha == fecha)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                total = group.Sum(x => x.Efectivo),
                seats = group.Sum(x => x.AlumnosPresentes)
            })
            .FirstOrDefaultAsync(cancellationToken);
        return new JsonResult(new
        {
            total = summary?.total ?? 0,
            seats = summary?.seats ?? 0
        });
    }

    public async Task<IActionResult> OnPostGuardarRegistroAsync(
        [FromBody] SaveRecordRequest request, CancellationToken cancellationToken)
    {
        var error = Validate(request);
        if (error is not null) return BadRequest(new { message = error });
        if (request.SourceConfirmed && !request.IsUnexpected)
        {
            return new ObjectResult(new
            {
                message = $"{request.Name.Trim()} ya fue cargado con anterioridad en ArtSpot. Los datos existentes no serán modificados."
            }) { StatusCode = StatusCodes.Status409Conflict };
        }

        var function = await db.Funciones.FirstOrDefaultAsync(
            x => x.ExternalFunctionKey == request.FunctionId, cancellationToken);
        if (function is null)
        {
            function = new FuncionSnapshot
            {
                ExternalFunctionKey = request.FunctionId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Funciones.Add(function);
        }
        function.Fecha = request.Date;
        function.Hora = request.Time;
        function.Sala = request.Room.Trim();
        function.ExternalSalaId = request.RoomId?.Trim() ?? "";
        function.UpdatedAt = DateTimeOffset.UtcNow;
        function.LastSyncedAt = DateTimeOffset.UtcNow;

        var normalizedName = request.Name.Trim();
        var duplicateExists = await db.RegistrosAsistencia.AnyAsync(
            x => x.FuncionSnapshotId == function.Id &&
                 x.Id != (request.Id ?? 0) &&
                 (x.NombreColegio == normalizedName ||
                  (!request.IsUnexpected &&
                   x.ReservaSnapshot != null &&
                   x.ReservaSnapshot.ExternalReservationId == request.SchoolId)),
            cancellationToken);
        if (duplicateExists)
        {
            return new ObjectResult(new
            {
                message = "Este colegio ya fue cargado. Usá Editar o + Sumar."
            }) { StatusCode = StatusCodes.Status409Conflict };
        }

        ReservaSnapshot? reservation = null;
        if (!request.IsUnexpected)
        {
            reservation = await db.Reservas.FirstOrDefaultAsync(
                x => x.ExternalReservationId == request.SchoolId, cancellationToken);
            if (reservation is null)
            {
                reservation = new ReservaSnapshot
                {
                    ExternalReservationId = request.SchoolId,
                    FuncionSnapshot = function
                };
                db.Reservas.Add(reservation);
            }
            reservation.Colegio = normalizedName;
            reservation.AlumnosEsperados = request.Expected;
            reservation.PrecioTicket = request.Ticket;
            reservation.ExternalDataHash = "";
            reservation.Activa = true;
            reservation.LastSyncedAt = DateTimeOffset.UtcNow;
        }

        RegistroAsistencia record;
        if (request.Id is > 0)
        {
            var existingRecord = await db.RegistrosAsistencia.FirstOrDefaultAsync(
                x => x.Id == request.Id && x.FuncionSnapshotId == function.Id, cancellationToken);
            if (existingRecord is null) return NotFound(new { message = "El registro ya no existe." });
            record = existingRecord;
        }
        else
        {
            record = new RegistroAsistencia
            {
                FuncionSnapshot = function,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.RegistrosAsistencia.Add(record);
        }

        var total = request.Students * request.Ticket;
        record.ReservaSnapshot = reservation;
        record.NombreColegio = normalizedName;
        record.EsInesperado = request.IsUnexpected;
        record.AlumnosPresentes = request.Students;
        record.AlumnosEsperados = request.Expected;
        record.ValorTicket = request.Ticket;
        record.Total = total;
        record.Efectivo = request.CashAmount;
        record.Transferencia = total - request.CashAmount;
        record.AceptaEfectivo = request.Cash;
        record.AceptaTransferencia = request.Transfer;
        record.SobreventaAutorizada = false;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return new JsonResult(ToResponse(record, request.SchoolId));
    }

    public async Task<IActionResult> OnPostSumarAlumnosAsync(
        [FromBody] AddStudentsRequest request, CancellationToken cancellationToken)
    {
        if (request.Id <= 0 || request.Amount <= 0)
            return BadRequest(new { message = "La cantidad debe ser mayor que cero." });
        var record = await db.RegistrosAsistencia
            .Include(item => item.ReservaSnapshot)
            .FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        if (record is null) return NotFound(new { message = "El registro ya no existe." });

        record.AlumnosPresentes += request.Amount;
        record.Total = record.AlumnosPresentes * record.ValorTicket;
        if (record.AceptaEfectivo && !record.AceptaTransferencia) record.Efectivo = record.Total;
        record.Transferencia = record.Total - record.Efectivo;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return new JsonResult(new
        {
            id = record.Id,
            students = record.AlumnosPresentes,
            cashAmount = record.Efectivo
        });
    }

    public async Task<IActionResult> OnPostEnviarArtSpotAsync(
        [FromBody] SendFunctionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FunctionId))
            return BadRequest(new { message = "No se identificó la función." });

        var records = await db.RegistrosAsistencia.AsNoTracking()
            .Include(item => item.ReservaSnapshot)
            .Where(item => item.FuncionSnapshot.ExternalFunctionKey == request.FunctionId)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (records.Count == 0)
            return BadRequest(new { message = "No hay colegios cargados para enviar." });

        var sent = 0;
        var skipped = 0;
        var failed = 0;
        var unexpected = 0;
        foreach (var record in records)
        {
            if (record.ReservaSnapshot is null)
            {
                unexpected++;
                continue;
            }

            var result = await writebackService.ConfirmAttendanceAsync(
                record.ReservaSnapshot.ExternalReservationId,
                record.AlumnosPresentes,
                cancellationToken);
            if (result.Succeeded) sent++;
            else if (result.Skipped) skipped++;
            else failed++;
        }

        var message = $"ArtSpot: {sent} enviado(s), {skipped} ya confirmado(s)";
        if (unexpected > 0) message += $", {unexpected} inesperado(s) omitido(s)";
        if (failed > 0) message += $", {failed} con error";
        message += ".";
        return new JsonResult(new { sent, skipped, failed, unexpected, message });
    }

    public async Task<IActionResult> OnPostEliminarRegistroAsync(
        [FromBody] DeleteRecordRequest request, CancellationToken cancellationToken)
    {
        var record = await db.RegistrosAsistencia.FindAsync([request.Id], cancellationToken);
        if (record is null) return NotFound(new { message = "El registro ya no existe." });
        db.RegistrosAsistencia.Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return new JsonResult(new { deleted = true });
    }

    private static object ToResponse(RegistroAsistencia x, string schoolId) => new
    {
        id = x.Id, schoolId, name = x.NombreColegio, students = x.AlumnosPresentes,
        expected = x.AlumnosEsperados, ticket = x.ValorTicket, cash = x.AceptaEfectivo,
        transfer = x.AceptaTransferencia,
        cashAmount = x.Efectivo
    };

    private static string? Validate(SaveRecordRequest x)
    {
        if (string.IsNullOrWhiteSpace(x.FunctionId) || string.IsNullOrWhiteSpace(x.Name) ||
            string.IsNullOrWhiteSpace(x.Room)) return "Faltan datos obligatorios.";
        if (x.Students < 0 || x.Expected < 0 || x.Ticket <= 0) return "Los valores ingresados no son válidos.";
        if (!x.Cash && !x.Transfer) return "Seleccioná al menos una forma de pago.";
        var total = x.Students * x.Ticket;
        if (x.CashAmount < 0 || x.CashAmount > total) return "El efectivo informado no es válido.";
        return null;
    }

    public sealed record SaveRecordRequest(
        long? Id, string FunctionId, DateOnly Date, TimeOnly Time, string Room,
        string? RoomId, string SchoolId, string Name, bool IsUnexpected,
        int Students, int Expected, decimal Ticket, bool Cash, bool Transfer,
        decimal CashAmount, bool SourceConfirmed);
    public sealed record AddStudentsRequest(long Id, int Amount);
    public sealed record DeleteRecordRequest(long Id);
    public sealed record SendFunctionRequest(string FunctionId);
}
