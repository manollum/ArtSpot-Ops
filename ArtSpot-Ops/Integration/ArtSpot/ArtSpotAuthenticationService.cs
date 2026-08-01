using Microsoft.Extensions.Options;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotAuthenticationService
{
    Task EnsureAuthenticatedAsync(bool forceRenewal = false, CancellationToken cancellationToken = default);
}

public sealed class ArtSpotAuthenticationService(
    IHttpClientFactory httpClientFactory,
    IOptions<ArtSpotOptions> options,
    ILogger<ArtSpotAuthenticationService> logger) : IArtSpotAuthenticationService
{
    private readonly SemaphoreSlim _loginLock = new(1, 1);
    private bool _authenticated;

    public async Task EnsureAuthenticatedAsync(
        bool forceRenewal = false,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            throw new InvalidOperationException(
                "La integración ArtSpot está deshabilitada. Configure ArtSpot:Enabled=true y los secretos de desarrollo.");
        }

        if (_authenticated && !forceRenewal)
        {
            return;
        }

        await _loginLock.WaitAsync(cancellationToken);
        try
        {
            if (_authenticated && !forceRenewal)
            {
                return;
            }

            var client = httpClientFactory.CreateClient(ArtSpotHttpClient.Name);
            using var loginPageResponse = await client.GetAsync(string.Empty, cancellationToken);
            loginPageResponse.EnsureSuccessStatusCode();
            var loginHtml = await loginPageResponse.Content.ReadAsStringAsync(cancellationToken);

            var loginForm = HtmlFormReader.ReadForms(loginHtml)
                .FirstOrDefault(form => form.Fields.Any(field => field.Type == "password"));

            // Si no hay formulario de contraseña, la CookieContainer conserva una sesión válida.
            if (loginForm is null)
            {
                _authenticated = true;
                logger.LogInformation("La sesión de ArtSpot ya estaba autenticada.");
                return;
            }

            var passwordFieldName = loginForm.Fields
                .First(field => field.Type == "password").Name;
            if (string.IsNullOrWhiteSpace(passwordFieldName))
            {
                throw new InvalidOperationException("El campo de contraseña de ArtSpot no tiene atributo name.");
            }

            var usernameFieldName = loginForm.Fields
                .FirstOrDefault(field => field.Type == "email")?.Name
                ?? loginForm.Fields.FirstOrDefault(field => field.Type == "text")?.Name;
            if (string.IsNullOrWhiteSpace(usernameFieldName))
            {
                throw new InvalidOperationException("No se pudo identificar el campo de usuario de ArtSpot.");
            }
            if (!string.Equals(loginForm.Method, "post", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"El formulario de login utiliza el método inesperado '{loginForm.Method}'.");
            }

            var values = loginForm.Fields
                .Where(field => field.Type == "hidden" && !string.IsNullOrWhiteSpace(field.Name))
                .ToDictionary(
                    field => field.Name,
                    field => field.Value,
                    StringComparer.Ordinal);
            values[usernameFieldName] = settings.Username;
            values[passwordFieldName] = settings.Password;

            var action = loginForm.Action;
            var loginTarget = string.IsNullOrWhiteSpace(action)
                ? loginPageResponse.RequestMessage?.RequestUri?.PathAndQuery ?? string.Empty
                : action;

            using var loginResponse = await client.PostAsync(
                loginTarget,
                new FormUrlEncodedContent(values),
                cancellationToken);
            loginResponse.EnsureSuccessStatusCode();
            var responseHtml = await loginResponse.Content.ReadAsStringAsync(cancellationToken);
            if (HtmlFormReader.ReadForms(responseHtml)
                .Any(form => form.Fields.Any(field => field.Type == "password")))
            {
                throw new UnauthorizedAccessException(
                    "ArtSpot rechazó el inicio de sesión. Revise las credenciales configuradas.");
            }

            _authenticated = true;
            logger.LogInformation("Inicio de sesión en ArtSpot exitoso.");
        }
        finally
        {
            _loginLock.Release();
        }
    }
}
