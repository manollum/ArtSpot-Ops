using ArtSpot_Ops.Integration.ArtSpot;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace ArtSpot_Ops.Pages.Diagnostics;

public sealed class ArtSpotModel(
    IWebHostEnvironment environment,
    IOptions<ArtSpotOptions> options,
    IArtSpotCalendarClient calendarClient,
    IArtSpotReservationClient reservationClient,
    IArtSpotDetailParser detailParser,
    IBuenosAiresClock clock,
    ILogger<ArtSpotModel> logger) : PageModel
{
    [BindProperty]
    public string ReservationId { get; set; } = string.Empty;

    public bool IntegrationEnabled => options.Value.Enabled;
    public bool HasBaseUrl => Uri.TryCreate(options.Value.BaseUrl, UriKind.Absolute, out _);
    public bool HasUsername => !string.IsNullOrWhiteSpace(options.Value.Username);
    public bool HasPassword => !string.IsNullOrWhiteSpace(options.Value.Password);
    public DateOnly TodayBuenosAires => clock.GetLocalDate();
    public IReadOnlyList<ArtSpotCalendarEventDto> Events { get; private set; } = [];
    public int TotalEvents { get; private set; }
    public int FutureEvents { get; private set; }
    public ArtSpotReservationDetailDto? Detail { get; private set; }
    public string? SuccessMessage { get; private set; }
    public string? ErrorMessage { get; private set; }

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();

    public async Task<IActionResult> OnPostSyncAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        try
        {
            var start = clock.GetLocalDate();
            var end = start.AddMonths(12);
            var allEvents = await calendarClient.GetEventsAsync(start, end, cancellationToken);
            TotalEvents = allEvents.Count;
            var future = allEvents
                .Where(item => item.StartLocal is not null &&
                    DateOnly.FromDateTime(item.StartLocal.Value) >= start)
                .OrderBy(item => item.StartLocal)
                .ToList();
            FutureEvents = future.Count;
            Events = future.Take(20).ToList();
            SuccessMessage = "Sesión válida y calendario consultado en modo de solo lectura.";
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Falló el diagnóstico de calendario ArtSpot.");
            ErrorMessage = ToSafeMessage(exception);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostDetailAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        try
        {
            var html = await reservationClient.GetDetailHtmlAsync(ReservationId, cancellationToken);
            Detail = await detailParser.ParseAsync(ReservationId, html, cancellationToken);
            SuccessMessage = $"Detalle {ReservationId} consultado en modo de solo lectura.";
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Falló el diagnóstico del detalle ArtSpot {ExternalReservationId}.", ReservationId);
            ErrorMessage = ToSafeMessage(exception);
        }

        return Page();
    }

    private static string ToSafeMessage(Exception exception) => exception switch
    {
        UnauthorizedAccessException => "No se pudo iniciar sesión en ArtSpot.",
        HttpRequestException => "No se pudo consultar ArtSpot. Revise la conexión y el estado del servicio.",
        TaskCanceledException => "La solicitud a ArtSpot excedió el tiempo de espera.",
        InvalidOperationException => exception.Message,
        ArgumentException => exception.Message,
        _ => "Ocurrió un error durante el diagnóstico. Consulte los logs técnicos."
    };
}
