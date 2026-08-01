using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotCalendarClient
{
    Task<IReadOnlyList<ArtSpotCalendarEventDto>> GetEventsAsync(
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken = default);
}

public sealed class ArtSpotCalendarClient(
    IHttpClientFactory httpClientFactory,
    IArtSpotAuthenticationService authenticationService,
    IOptions<ArtSpotOptions> options,
    ILogger<ArtSpotCalendarClient> logger) : IArtSpotCalendarClient
{
    public async Task<IReadOnlyList<ArtSpotCalendarEventDto>> GetEventsAsync(
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken = default)
    {
        await authenticationService.EnsureAuthenticatedAsync(cancellationToken: cancellationToken);

        var path = QueryHelpers.AddQueryString(options.Value.CalendarPath, new Dictionary<string, string?>
        {
            ["START"] = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["END"] = end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        });

        var client = httpClientFactory.CreateClient(ArtSpotHttpClient.Name);
        var startedAt = DateTimeOffset.UtcNow;
        using var response = await client.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized || !IsJson(response))
        {
            await authenticationService.EnsureAuthenticatedAsync(true, cancellationToken);
            using var retry = await client.GetAsync(path, cancellationToken);
            retry.EnsureSuccessStatusCode();
            return await ReadEventsAsync(retry, startedAt, cancellationToken);
        }

        response.EnsureSuccessStatusCode();
        return await ReadEventsAsync(response, startedAt, cancellationToken);
    }

    private static bool IsJson(HttpResponseMessage response) =>
        response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true;

    private async Task<IReadOnlyList<ArtSpotCalendarEventDto>> ReadEventsAsync(
        HttpResponseMessage response,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var events = await response.Content.ReadFromJsonAsync<List<ArtSpotCalendarEventDto>>(
            cancellationToken: cancellationToken) ?? [];
        logger.LogInformation(
            "Calendario ArtSpot leído: {EventCount} eventos en {ElapsedMs} ms, status {StatusCode}.",
            events.Count,
            (DateTimeOffset.UtcNow - startedAt).TotalMilliseconds,
            (int)response.StatusCode);
        return events;
    }
}
