using ArtSpot_Ops.Integration.ArtSpot;
using ArtSpot_Ops.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddRazorPages();
var dataProtectionKeysPath = Path.Combine(
    Environment.GetEnvironmentVariable("HOME") ?? builder.Environment.ContentRootPath,
    "ASP.NET",
    "DataProtection-Keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .SetApplicationName("ArtSpot-Ops");
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/Login";
        options.Cookie.Name = "ArtSpotOps.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.IsEssential = true;
        options.Cookie.MaxAge = TimeSpan.FromDays(30);
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());
builder.Services.AddScoped<IPasswordHasher<UsuarioApp>, PasswordHasher<UsuarioApp>>();

var artSpotOpsConnection = builder.Configuration.GetConnectionString("ArtSpotOps");
if (string.IsNullOrWhiteSpace(artSpotOpsConnection))
{
    throw new InvalidOperationException(
        "Falta ConnectionStrings:ArtSpotOps. Configúrela mediante User Secrets o variables de entorno.");
}
builder.Services.AddDbContext<ArtSpotOpsDbContext>(options =>
    options.UseSqlServer(artSpotOpsConnection));

builder.Services
    .AddOptions<ArtSpotOptions>()
    .Bind(builder.Configuration.GetSection(ArtSpotOptions.SectionName))
    .Validate(options => !options.Enabled || Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "ArtSpot:BaseUrl debe ser una URL absoluta válida.")
    .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.Username),
        "ArtSpot:Username es obligatorio cuando la integración está habilitada.")
    .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.Password),
        "ArtSpot:Password es obligatorio cuando la integración está habilitada.")
    .Validate(options => options.RequestTimeoutSeconds > 0,
        "ArtSpot:RequestTimeoutSeconds debe ser mayor que cero.")
    .Validate(options => options.MaxConcurrentDetailRequests is > 0 and <= 10,
        "ArtSpot:MaxConcurrentDetailRequests debe estar entre 1 y 10.")
    .Validate(options => options.CacheMinutes > 0,
        "ArtSpot:CacheMinutes debe ser mayor que cero.")
    .ValidateOnStart();

builder.Services.AddSingleton(new CookieContainer());
builder.Services.AddHttpClient(ArtSpotHttpClient.Name, (services, client) =>
{
    var options = services.GetRequiredService<IOptions<ArtSpotOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("ArtSpot-Ops/1.0");
})
.ConfigurePrimaryHttpMessageHandler(services => new HttpClientHandler
{
    CookieContainer = services.GetRequiredService<CookieContainer>(),
    UseCookies = true,
    AllowAutoRedirect = true,
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
});

builder.Services.AddSingleton<IArtSpotAuthenticationService, ArtSpotAuthenticationService>();
builder.Services.AddScoped<IArtSpotCalendarClient, ArtSpotCalendarClient>();
builder.Services.AddScoped<IArtSpotReservationClient, ArtSpotReservationClient>();
builder.Services.AddSingleton<IArtSpotDetailParser, ArtSpotDetailParser>();
builder.Services.AddSingleton<IBuenosAiresClock, BuenosAiresClock>();
builder.Services.AddSingleton<IPaymentExpectationParser, PaymentExpectationParser>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IArtSpotSyncService, ArtSpotSyncService>();
builder.Services.AddSingleton<IArtSpotRefreshQueue, ArtSpotRefreshQueue>();
builder.Services.AddHostedService<ArtSpotRefreshWorker>();
builder.Services.AddScoped<IArtSpotWritebackService, ArtSpotWritebackService>();

var app = builder.Build();

try
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    var migrationDb = migrationScope.ServiceProvider.GetRequiredService<ArtSpotOpsDbContext>();
    await migrationDb.Database.MigrateAsync();
    app.Logger.LogInformation("Migraciones de ArtSpot Ops aplicadas correctamente.");
}
catch (Exception exception)
{
    app.Logger.LogCritical(
        exception,
        "No se pudieron aplicar las migraciones de ArtSpot Ops.");
    throw;
}

var bootstrapEmail = builder.Configuration["BootstrapAdmin:Email"];
var bootstrapPassword = builder.Configuration["BootstrapAdmin:Password"];
var bootstrapName = builder.Configuration["BootstrapAdmin:Name"] ?? "Administrador";
if (!string.IsNullOrWhiteSpace(bootstrapEmail) &&
    !string.IsNullOrWhiteSpace(bootstrapPassword))
{
    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ArtSpotOpsDbContext>();
        var normalizedEmail = bootstrapEmail.Trim().ToUpperInvariant();
        var user = await db.Usuarios
            .SingleOrDefaultAsync(user => user.EmailNormalizado == normalizedEmail);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<UsuarioApp>>();

        if (user is null)
        {
            user = new UsuarioApp
            {
                Email = bootstrapEmail.Trim(),
                EmailNormalizado = normalizedEmail,
                Nombre = bootstrapName.Trim(),
                Activo = true,
                EsAdministrador = true,
                CreadoAt = DateTimeOffset.UtcNow
            };
            user.PasswordHash = hasher.HashPassword(user, bootstrapPassword);
            db.Usuarios.Add(user);
            app.Logger.LogInformation("Usuario administrador inicial creado.");
        }
        else
        {
            user.Email = bootstrapEmail.Trim();
            user.Nombre = bootstrapName.Trim();
            user.Activo = true;
            user.EsAdministrador = true;
            app.Logger.LogInformation("Usuario administrador inicial verificado sin recalcular su contraseña.");
        }

        await db.SaveChangesAsync();
    }
    catch (Exception exception)
    {
        app.Logger.LogWarning(
            exception,
            "No se pudo crear el administrador inicial. Verifique la migración y la conexión.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();
app.Run();
