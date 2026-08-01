using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotDetailParser
{
    Task<ArtSpotReservationDetailDto> ParseAsync(
        string reservationId,
        string html,
        CancellationToken cancellationToken = default);
}

public sealed class ArtSpotDetailParser : IArtSpotDetailParser
{
    private static readonly CultureInfo ArgentineCulture = CultureInfo.GetCultureInfo("es-AR");

    public Task<ArtSpotReservationDetailDto> ParseAsync(
        string reservationId,
        string html,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rawFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var field in HtmlFormReader.ReadFields(html))
        {
            if (string.Equals(field.Name, "__RequestVerificationToken", StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(field.Name))
            {
                // ASP.NET MVC emite checkbox + hidden con el mismo name.
                // El hidden "false" no debe reemplazar al estado real del checkbox.
                if (!(field.Type == "hidden" &&
                      rawFields.TryGetValue(field.Name, out var existing) &&
                      bool.TryParse(existing, out _)))
                {
                    rawFields[field.Name] = field.Value;
                }
            }

            if (!string.IsNullOrWhiteSpace(field.Id) &&
                !string.Equals(field.Id, field.Name, StringComparison.OrdinalIgnoreCase))
            {
                rawFields[$"#{field.Id}"] = field.Value;
            }

            if (!string.IsNullOrWhiteSpace(field.SelectedText))
            {
                var key = !string.IsNullOrWhiteSpace(field.Name) ? field.Name : field.Id;
                rawFields[$"{key}__TEXT"] = field.SelectedText;
            }
        }

        var warnings = new List<string>();
        AddMissingWarning(rawFields, warnings, "CAPACIDAD_MAXIMO");
        AddMissingWarning(rawFields, warnings, "TQ_ESPECIAL");
        AddMissingWarning(rawFields, warnings, "TT_REAL");

        var result = new ArtSpotReservationDetailDto
        {
            ExternalReservationId = reservationId,
            Colegio = GetFirst(rawFields, "COLEGIO", "ID_COLEGIO__TEXT"),
            Sala = GetFirst(rawFields, "SALA", "ID_SALA__TEXT"),
            ExternalColegioId = GetFirst(rawFields, "ID_COLEGIO"),
            ExternalSalaId = GetFirst(rawFields, "ID_SALA"),
            ObservacionesColegio = GetFirst(rawFields, "OBSERVACIONES_COLEGIO", "OBSERVACION_COLEGIO"),
            ObservacionesSala = GetFirst(rawFields, "OBSERVACIONES_SALA", "OBSERVACION_SALA"),
            ObservacionesBoleteria = GetFirst(rawFields, "OBSERVACIONES_BOLETERIA", "OBSERVACION_BOLETERIA"),
            ObservacionesAcomodacion = GetFirst(rawFields, "OBSERVACIONES_ACOMODACION", "OBSERVACION_ACOMODACION"),
            CapacidadMaxima = ParseNullableInt(GetFirst(rawFields, "CAPACIDAD_MAXIMO")),
            TicketsEsperados = ParseNullableInt(GetFirst(rawFields, "TQ_NORMAL")),
            PrecioTicket = ParseNullableDecimalEsAr(GetFirst(rawFields, "TP_NORMAL")),
            TotalEsperado = ParseNullableDecimalEsAr(GetFirst(rawFields, "TT_NORMAL")),
            TicketsEspeciales = ParseNullableInt(GetFirst(rawFields, "TQ_ESPECIAL")),
            PrecioEspecial = ParseNullableDecimalEsAr(GetFirst(rawFields, "TP_ESPECIAL")),
            TotalEspecial = ParseNullableDecimalEsAr(GetFirst(rawFields, "TT_ESPECIAL")),
            TicketsReales = ParseNullableInt(GetFirst(rawFields, "TQ_REAL")),
            PrecioReal = ParseNullableDecimalEsAr(GetFirst(rawFields, "TP_REAL")),
            TotalReal = ParseNullableDecimalEsAr(GetFirst(rawFields, "TT_REAL")),
            Confirmado = ParseNullableBool(GetFirst(rawFields, "CONFIRMADO")),
            SinCosto = ParseNullableBool(GetFirst(rawFields, "SIN_COSTO")),
            RawHtmlHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html))),
            FetchedAtUtc = DateTimeOffset.UtcNow,
            RawFields = rawFields,
            Warnings = warnings
        };

        return Task.FromResult(result);
    }

    private static void AddMissingWarning(
        IReadOnlyDictionary<string, string> fields,
        ICollection<string> warnings,
        string field)
    {
        if (!fields.ContainsKey(field) && !fields.ContainsKey($"#{field}"))
        {
            warnings.Add($"No se encontró el campo confirmado {field}.");
        }
    }

    private static string? GetFirst(
        IReadOnlyDictionary<string, string> fields,
        params string[] keys)
    {
        foreach (var key in keys)
        {
            if (fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return NormalizeText(value);
            }

            if (fields.TryGetValue($"#{key}", out value) && !string.IsNullOrWhiteSpace(value))
            {
                return NormalizeText(value);
            }
        }

        return null;
    }

    public static int? ParseNullableInt(string? value)
    {
        var normalized = NormalizeNumeric(value);
        return int.TryParse(normalized, NumberStyles.Integer | NumberStyles.AllowThousands, ArgentineCulture, out var result)
            ? result
            : null;
    }

    public static decimal? ParseNullableDecimalEsAr(string? value)
    {
        var normalized = NormalizeNumeric(value);
        return decimal.TryParse(normalized, NumberStyles.Number | NumberStyles.AllowCurrencySymbol, ArgentineCulture, out var result)
            ? result
            : null;
    }

    public static bool? ParseNullableBool(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (bool.TryParse(value, out var parsed))
        {
            return parsed;
        }

        return value.Trim() switch
        {
            "1" or "SI" or "Sí" or "si" or "sí" => true,
            "0" or "NO" or "No" or "no" => false,
            _ => null
        };
    }

    public static string NormalizeText(string? value) =>
        string.Join(' ', (value ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string NormalizeNumeric(string? value)
    {
        var normalized = NormalizeText(value).Replace("$", string.Empty, StringComparison.Ordinal).Trim();
        return normalized is "" or "-" ? string.Empty : normalized;
    }
}
