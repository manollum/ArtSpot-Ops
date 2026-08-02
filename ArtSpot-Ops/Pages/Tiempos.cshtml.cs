using ArtSpot_Ops.Integration.ArtSpot;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ArtSpot_Ops.Pages;

public sealed class TiemposModel(
    IArtSpotSyncService syncService,
    IBuenosAiresClock clock,
    IOptions<ArtSpotOptions> options,
    ILogger<TiemposModel> logger) : PageModel
{
    public DateOnly SelectedDate { get; private set; }
    public DateOnly Today { get; private set; }
    public string? TimesDataJson { get; private set; }
    public string? IntegrationMessage { get; private set; }
    public bool SyncRequested { get; private set; }
    public bool SyncSucceeded { get; private set; }

    public async Task OnGetAsync(DateOnly? fecha, bool sincronizar, CancellationToken cancellationToken)
    {
        var today = clock.GetLocalDate();
        SyncRequested = sincronizar;
        Today = today;
        SelectedDate = fecha is not null && fecha.Value >= today ? fecha.Value : today;

        if (!options.Value.Enabled)
        {
            TimesDataJson = JsonSerializer.Serialize(new
            {
                date = SelectedDate.ToString("yyyy-MM-dd"),
                source = "demo",
                functions = new[]
                {
                    new { id = "1", label = "1.ª función · 11:00", time = "11:00", room = "Sala Principal" },
                    new { id = "2", label = "2.ª función · 14:30", time = "14:30", room = "Sala Principal" }
                }
            });
            IntegrationMessage = "Horarios de demostración.";
            return;
        }

        try
        {
            var functions = sincronizar
                ? await syncService.RefreshFunctionsForDateAsync(SelectedDate, cancellationToken)
                : await syncService.GetFunctionsForDateAsync(SelectedDate, cancellationToken);
            SyncSucceeded = sincronizar;
            TimesDataJson = JsonSerializer.Serialize(new
            {
                date = SelectedDate.ToString("yyyy-MM-dd"),
                source = "ArtSpot",
                functions = functions.Select((function, index) => new
                {
                    id = function.IdInternoCalculado,
                    label = $"{index + 1}.ª función · {function.Hora:HH\\:mm}",
                    time = function.Hora.ToString("HH:mm"),
                    room = function.Sala
                })
            });
            IntegrationMessage = functions.Count > 0
                ? sincronizar
                    ? "Horarios sincronizados nuevamente desde ArtSpot."
                    : syncService.LastResultWasPersistentCache
                    ? "Mostrando los últimos horarios disponibles. Actualizando ArtSpot en segundo plano."
                    : "Horarios sincronizados desde ArtSpot."
                : "No se registran funciones para este día.";
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "No se pudieron cargar tiempos externos para {SelectedDate}.", SelectedDate);
            IntegrationMessage = "No se pudieron consultar los horarios de ArtSpot.";
        }
    }
}
