using ArtSpot_Ops.Data;
using ArtSpot_Ops.Integration.ArtSpot;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Pages;

public sealed class HistorialCobrosModel(
    ArtSpotOpsDbContext db,
    IBuenosAiresClock clock) : PageModel
{
    public IReadOnlyList<DayGroup> Days { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var today = clock.GetLocalDate();
        var records = await db.RegistrosAsistencia.AsNoTracking()
            .Where(record => record.FuncionSnapshot.Fecha < today)
            .OrderByDescending(record => record.FuncionSnapshot.Fecha)
            .ThenByDescending(record => record.FuncionSnapshot.Hora)
            .ThenBy(record => record.NombreColegio)
            .Select(record => new HistoryRecord(
                record.FuncionSnapshot.Fecha,
                record.FuncionSnapshot.Hora,
                record.NombreColegio,
                record.AlumnosPresentes,
                record.Total,
                record.Efectivo,
                record.Transferencia))
            .Take(500)
            .ToListAsync(cancellationToken);

        Days = records
            .GroupBy(record => record.Date)
            .Select(group => new DayGroup(
                group.Key,
                group.Sum(record => record.Students),
                group.Sum(record => record.Total),
                group.Sum(record => record.Cash),
                group.ToList()))
            .ToList();
    }

    public sealed record HistoryRecord(
        DateOnly Date,
        TimeOnly Time,
        string School,
        int Students,
        decimal Total,
        decimal Cash,
        decimal Transfer);

    public sealed record DayGroup(
        DateOnly Date,
        int Students,
        decimal Total,
        decimal Cash,
        IReadOnlyList<HistoryRecord> Records);
}
