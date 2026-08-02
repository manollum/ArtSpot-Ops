using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ArtSpot_Ops.Data;
using ArtSpot_Ops.Integration.ArtSpot;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Pages;

public sealed class ObservacionesModel(
    ArtSpotOpsDbContext db) : PageModel
{
    private static readonly IReadOnlyDictionary<string, (string Label, string Iana)> Zones =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["argentina"] = ("Argentina", "America/Argentina/Buenos_Aires"),
            ["chile"] = ("Chile", "America/Santiago"),
            ["costa-rica"] = ("Costa Rica", "America/Costa_Rica"),
            ["uruguay"] = ("Uruguay", "America/Montevideo"),
            ["taiwan"] = ("Taiwán", "Asia/Taipei"),
            ["turquia"] = ("Turquía", "Europe/Istanbul")
        };

    public DateOnly SelectedDate { get; private set; }
    public DateOnly Today { get; private set; }
    public string ZoneKey { get; private set; } = "argentina";
    public string ZoneLabel => Zones[ZoneKey].Label;
    public bool CanCreate => SelectedDate == Today;
    public IReadOnlyList<ObservacionDiaria> Entries { get; private set; } = [];
    public IReadOnlyList<ObservacionDiaria> HistoricalEntries { get; private set; } = [];

    private long CurrentUserId =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData]
    public string? SuccessMessage { get; set; }

    public async Task OnGetAsync(
        DateOnly? fecha, long? editId, string? zona, CancellationToken cancellationToken)
    {
        SetZone(zona);
        SelectedDate = fecha is not null && fecha.Value <= Today ? fecha.Value : Today;
        Input.Fecha = SelectedDate;
        Input.Zona = ZoneKey;
        if (editId is > 0)
        {
            var entry = await db.ObservacionesDiarias.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == editId && item.Fecha == SelectedDate,
                    cancellationToken);
            if (entry is not null)
            {
                if (CanModify(entry))
                {
                    Input.Id = entry.Id;
                    Input.Observacion = entry.Texto;
                }
                else
                {
                    SuccessMessage = "Solo el encargado que escribió esta observación puede editarla.";
                }
            }
        }
        await LoadEntriesAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var currentUserName = User.Identity?.Name?.Trim();
        if (string.IsNullOrWhiteSpace(currentUserName)) return Challenge();

        SelectedDate = Input.Fecha;
        SetZone(Input.Zona);
        if (Input.Id is null && Input.Fecha != Today)
        {
            ModelState.AddModelError(string.Empty,
                "Solo se pueden agregar observaciones en la fecha actual.");
        }
        if (!ModelState.IsValid)
        {
            await LoadEntriesAsync(cancellationToken);
            return Page();
        }

        if (Input.Id is > 0)
        {
            var entry = await db.ObservacionesDiarias.FirstOrDefaultAsync(
                item => item.Id == Input.Id && item.Fecha == Input.Fecha,
                cancellationToken);
            if (entry is null) return NotFound();
            if (!CanModify(entry)) return Forbid();
            entry.AutorUsuarioId ??= CurrentUserId;
            entry.Texto = Input.Observacion.Trim();
            SuccessMessage = "Observación actualizada.";
        }
        else
        {
            db.ObservacionesDiarias.Add(new ObservacionDiaria
            {
                Fecha = Input.Fecha,
                AutorUsuarioId = CurrentUserId,
                NombreEncargado = currentUserName,
                Texto = Input.Observacion.Trim(),
                CreadaAt = DateTimeOffset.UtcNow
            });
            SuccessMessage = "Observación guardada.";
        }
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage(new { fecha = Input.Fecha.ToString("yyyy-MM-dd"), zona = ZoneKey });
    }

    public async Task<IActionResult> OnPostEliminarAsync(
        long id, DateOnly fecha, string? zona, CancellationToken cancellationToken)
    {
        SetZone(zona);
        var entry = await db.ObservacionesDiarias.FirstOrDefaultAsync(
            item => item.Id == id && item.Fecha == fecha, cancellationToken);
        if (entry is null) return NotFound();
        if (!CanModify(entry)) return Forbid();

        db.ObservacionesDiarias.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = "Observación eliminada.";
        return RedirectToPage(new { fecha = fecha.ToString("yyyy-MM-dd"), zona = ZoneKey });
    }

    public string FormatLocalTime(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(Zones[ZoneKey].Iana))
            .ToString("HH:mm");

    public string FormatEntryDateTime(ObservacionDiaria entry)
    {
        var localTime = TimeZoneInfo.ConvertTime(entry.CreadaAt,
            TimeZoneInfo.FindSystemTimeZoneById(Zones[ZoneKey].Iana));
        return $"{entry.Fecha:dd/MM/yyyy} · {localTime:HH:mm}";
    }

    public bool CanModify(ObservacionDiaria entry)
    {
        if (entry.AutorUsuarioId.HasValue)
        {
            return CurrentUserId > 0 && entry.AutorUsuarioId.Value == CurrentUserId;
        }

        // Compatibilidad con observaciones creadas antes de guardar el ID del autor.
        return string.Equals(entry.NombreEncargado?.Trim(), User.Identity?.Name?.Trim(),
            StringComparison.OrdinalIgnoreCase);
    }

    private void SetZone(string? requestedKey)
    {
        ZoneKey = requestedKey is not null && Zones.ContainsKey(requestedKey)
            ? requestedKey.ToLowerInvariant()
            : "argentina";
        var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById(Zones[ZoneKey].Iana));
        Today = DateOnly.FromDateTime(localNow.DateTime);
    }

    private async Task LoadEntriesAsync(CancellationToken cancellationToken)
    {
        Entries = await db.ObservacionesDiarias.AsNoTracking()
            .Where(item => item.Fecha == SelectedDate)
            .OrderByDescending(item => item.CreadaAt)
            .ToListAsync(cancellationToken);

        HistoricalEntries = await db.ObservacionesDiarias.AsNoTracking()
            .Where(item => item.Fecha != SelectedDate)
            .OrderByDescending(item => item.Fecha)
            .ThenByDescending(item => item.CreadaAt)
            .ToListAsync(cancellationToken);
    }

    public sealed class InputModel
    {
        public long? Id { get; set; }

        [Required]
        public DateOnly Fecha { get; set; }

        public string Zona { get; set; } = "argentina";

        [Required(ErrorMessage = "Escribí una observación.")]
        [StringLength(2000)]
        public string Observacion { get; set; } = string.Empty;
    }
}
