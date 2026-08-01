using Microsoft.Extensions.Options;
using System.Net;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotReservationClient
{
    Task<string> GetDetailHtmlAsync(string reservationId, CancellationToken cancellationToken = default);
}

public sealed class ArtSpotReservationClient(
    IHttpClientFactory httpClientFactory,
    IArtSpotAuthenticationService authenticationService,
    IOptions<ArtSpotOptions> options,
    ILogger<ArtSpotReservationClient> logger) : IArtSpotReservationClient
{
    public async Task<string> GetDetailHtmlAsync(
        string reservationId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reservationId) ||
            reservationId.Any(character => !char.IsDigit(character)))
        {
            throw new ArgumentException("El ID externo debe contener únicamente números.", nameof(reservationId));
        }

        await authenticationService.EnsureAuthenticatedAsync(cancellationToken: cancellationToken);
        var path = string.Format(options.Value.DetailPathTemplate, Uri.EscapeDataString(reservationId));
        var client = httpClientFactory.CreateClient(ArtSpotHttpClient.Name);
        using var response = await client.GetAsync(path, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await authenticationService.EnsureAuthenticatedAsync(true, cancellationToken);
            using var retry = await client.GetAsync(path, cancellationToken);
            retry.EnsureSuccessStatusCode();
            return await ReadHtmlAsync(retry, reservationId, cancellationToken);
        }

        response.EnsureSuccessStatusCode();
        var html = await ReadHtmlAsync(response, reservationId, cancellationToken);
        if (ContainsLoginForm(html))
        {
            await authenticationService.EnsureAuthenticatedAsync(true, cancellationToken);
            using var retry = await client.GetAsync(path, cancellationToken);
            retry.EnsureSuccessStatusCode();
            html = await ReadHtmlAsync(retry, reservationId, cancellationToken);
            if (ContainsLoginForm(html))
            {
                throw new UnauthorizedAccessException("La sesión de ArtSpot venció y no pudo renovarse.");
            }
        }

        return html;
    }

    private async Task<string> ReadHtmlAsync(
        HttpResponseMessage response,
        string reservationId,
        CancellationToken cancellationToken)
    {
        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogInformation(
            "Detalle ArtSpot leído para reserva {ExternalReservationId}, status {StatusCode}.",
            reservationId,
            (int)response.StatusCode);
        return html;
    }

    private static bool ContainsLoginForm(string html) =>
        HtmlFormReader.ReadForms(html)
            .Any(form => form.Fields.Any(field => field.Type == "password"));
}
