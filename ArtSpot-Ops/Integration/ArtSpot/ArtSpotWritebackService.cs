using System.Globalization;
using System.Net;
using Microsoft.Extensions.Options;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotWritebackService
{
    Task<ArtSpotWritebackResult> ConfirmAttendanceAsync(
        string externalReservationId,
        int actualStudents,
        CancellationToken cancellationToken = default);
}

public sealed record ArtSpotWritebackResult(
    bool Attempted,
    bool Succeeded,
    bool Skipped,
    string Message);

public sealed class ArtSpotWritebackService(
    IArtSpotReservationClient reservationClient,
    IHttpClientFactory httpClientFactory,
    IArtSpotAuthenticationService authenticationService,
    IOptions<ArtSpotOptions> options,
    ILogger<ArtSpotWritebackService> logger) : IArtSpotWritebackService
{
    public async Task<ArtSpotWritebackResult> ConfirmAttendanceAsync(
        string externalReservationId,
        int actualStudents,
        CancellationToken cancellationToken = default)
    {
        if (!options.Value.WritebackEnabled)
        {
            return new(false, false, false, "Sincronización con ArtSpot deshabilitada.");
        }
        if (actualStudents < 0)
        {
            return new(true, false, false, "La cantidad real no es válida.");
        }

        try
        {
            var html = await reservationClient.GetDetailHtmlAsync(
                externalReservationId, cancellationToken);
            var form = HtmlFormReader.ReadForms(html)
                .FirstOrDefault(item =>
                    item.Method.Equals("post", StringComparison.OrdinalIgnoreCase) &&
                    item.Fields.Any(field => field.Name == "TQ_REAL") &&
                    item.Fields.Any(field => field.Name == "CONFIRMADO"));
            if (form is null)
            {
                return new(true, false, false, "ArtSpot no devolvió el formulario de cierre esperado.");
            }

            var alreadyConfirmedText = form.Fields
                .FirstOrDefault(field =>
                    field.Name == "CONFIRMADO" && field.Type == "checkbox")?.Value;
            if (bool.TryParse(alreadyConfirmedText, out var alreadyConfirmed) && alreadyConfirmed)
            {
                return new(
                    false,
                    false,
                    true,
                    "La reserva ya estaba confirmada en ArtSpot; no se envió.");
            }

            var values = form.Fields
                .Where(field => !string.IsNullOrWhiteSpace(field.Name) &&
                                field.Type is not "submit" and not "button")
                .Select(field => new KeyValuePair<string, string>(field.Name, field.Value))
                .ToList();
            ReplaceFirst(values, "TQ_REAL", actualStudents.ToString(CultureInfo.InvariantCulture));
            ReplaceFirst(values, "CONFIRMADO", "true");

            await authenticationService.EnsureAuthenticatedAsync(cancellationToken: cancellationToken);
            var client = httpClientFactory.CreateClient(ArtSpotHttpClient.Name);
            var action = string.IsNullOrWhiteSpace(form.Action)
                ? string.Format(options.Value.DetailPathTemplate, externalReservationId)
                : form.Action;
            using var response = await client.PostAsync(
                action, new FormUrlEncodedContent(values), cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new(true, false, false, "ArtSpot rechazó la sesión de escritura.");
            }
            if (!response.IsSuccessStatusCode)
            {
                return new(true, false, false, $"ArtSpot respondió con estado {(int)response.StatusCode}.");
            }

            var verificationHtml = await reservationClient.GetDetailHtmlAsync(
                externalReservationId, cancellationToken);
            var verificationFields = HtmlFormReader.ReadFields(verificationHtml);
            var storedStudents = verificationFields
                .FirstOrDefault(field => field.Name == "TQ_REAL")?.Value;
            var storedConfirmed = verificationFields
                .FirstOrDefault(field =>
                    field.Name == "CONFIRMADO" && field.Type == "checkbox")?.Value;
            if (!int.TryParse(storedStudents, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var verifiedStudents) ||
                verifiedStudents != actualStudents ||
                !bool.TryParse(storedConfirmed, out var verifiedConfirmed) ||
                !verifiedConfirmed)
            {
                return new(
                    true,
                    false,
                    false,
                    "ArtSpot respondió, pero no confirmó los valores guardados.");
            }

            logger.LogInformation(
                "Asistencia sincronizada con ArtSpot para reserva {ExternalReservationId}: {ActualStudents}.",
                externalReservationId,
                actualStudents);
            return new(true, true, false, "Sincronizado con ArtSpot.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "Falló la sincronización de asistencia con ArtSpot para {ExternalReservationId}.",
                externalReservationId);
            return new(true, false, false, "Guardado localmente; quedó pendiente sincronizar con ArtSpot.");
        }
    }

    private static void ReplaceFirst(
        IList<KeyValuePair<string, string>> values,
        string name,
        string value)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (values[index].Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                values[index] = new(name, value);
                return;
            }
        }
        throw new InvalidOperationException($"El formulario de ArtSpot no contiene {name}.");
    }

}
