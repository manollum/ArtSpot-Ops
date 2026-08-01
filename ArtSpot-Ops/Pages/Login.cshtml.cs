using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ArtSpot_Ops.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Pages;

[AllowAnonymous]
public sealed class LoginModel(
    ArtSpotOpsDbContext db,
    IPasswordHasher<UsuarioApp> passwordHasher) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; private set; }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = IsLocal(returnUrl) ? returnUrl : "/";
    }

    public async Task<IActionResult> OnPostAsync(
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        ReturnUrl = IsLocal(returnUrl) ? returnUrl : "/";
        if (!ModelState.IsValid) return Page();

        var normalizedEmail = Input.Email.Trim().ToUpperInvariant();
        var user = await db.Usuarios.FirstOrDefaultAsync(
            item => item.EmailNormalizado == normalizedEmail && item.Activo,
            cancellationToken);
        if (user is null ||
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, Input.Password) ==
            PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Email o contraseña incorrectos.");
            return Page();
        }

        user.UltimoAccesoAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Nombre),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.EsAdministrador ? "Administrador" : "Encargado")
        };
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(
                claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties
            {
                IsPersistent = true,
                AllowRefresh = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
            });
        return LocalRedirect(ReturnUrl!);
    }

    public async Task<IActionResult> OnPostSalirAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Login");
    }

    private bool IsLocal(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Url.IsLocalUrl(value);

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Ingresá tu email.")]
        [EmailAddress(ErrorMessage = "El email no es válido.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá tu contraseña.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
