using System.ComponentModel.DataAnnotations;
using ArtSpot_Ops.Data;
using ArtSpot_Ops.Integration.ArtSpot;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Pages;

public sealed class ObservacionesModel(
    ArtSpotOpsDbContext db,
    IBuenosAiresClock clock) : PageModel
{
    public DateOnly SelectedDate { get; private set; }
    public DateOnly Today => clock.GetLocalDate();
    public bool CanCreate => SelectedDate == Today;
    public IReadOnlyList<ObservacionDiaria> Entries { get; private set; } = [];

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData]
    public string? SuccessMessage { get; set; }

    public async Task OnGetAsync(
        DateOnly? fecha, long? editId, CancellationToken cancellationToken)
    {
        var today = clock.GetLocalDate();
        SelectedDate = fecha is not null && fecha.Value <= today ? fecha.Value : today;
        Input.Fecha = SelectedDate;
        if (editId is > 0)
        {
            var entry = await db.ObservacionesDiarias.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == editId && item.Fecha == SelectedDate,
                    cancellationToken);
            if (entry is not null)
            {
                Input.Id = entry.Id;
                Input.Observacion = entry.Texto;
            }
        }
        await LoadEntriesAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var currentUserName = User.Identity?.Name?.Trim();
        if (string.IsNullOrWhiteSpace(currentUserName)) return Challenge();

        SelectedDate = Input.Fecha;
        if (Input.Id is null && Input.Fecha != clock.GetLocalDate())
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
            entry.NombreEncargado = currentUserName;
            entry.Texto = Input.Observacion.Trim();
            SuccessMessage = "Observación actualizada.";
        }
        else
        {
            db.ObservacionesDiarias.Add(new ObservacionDiaria
            {
                Fecha = Input.Fecha,
                NombreEncargado = currentUserName,
                Texto = Input.Observacion.Trim(),
                CreadaAt = DateTimeOffset.UtcNow
            });
            SuccessMessage = "Observación guardada.";
        }
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage(new { fecha = Input.Fecha.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> OnPostEliminarAsync(
        long id, DateOnly fecha, CancellationToken cancellationToken)
    {
        var entry = await db.ObservacionesDiarias.FirstOrDefaultAsync(
            item => item.Id == id && item.Fecha == fecha, cancellationToken);
        if (entry is null) return NotFound();

        db.ObservacionesDiarias.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = "Observación eliminada.";
        return RedirectToPage(new { fecha = fecha.ToString("yyyy-MM-dd") });
    }

    private async Task LoadEntriesAsync(CancellationToken cancellationToken)
    {
        Entries = await db.ObservacionesDiarias.AsNoTracking()
            .Where(item => item.Fecha == SelectedDate)
            .OrderByDescending(item => item.CreadaAt)
            .ToListAsync(cancellationToken);
    }

    public sealed class InputModel
    {
        public long? Id { get; set; }

        [Required]
        public DateOnly Fecha { get; set; }

        [Required(ErrorMessage = "Escribí una observación.")]
        [StringLength(2000)]
        public string Observacion { get; set; } = string.Empty;
    }
}
