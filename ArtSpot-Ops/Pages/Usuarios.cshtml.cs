using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ArtSpot_Ops.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ArtSpot_Ops.Pages;

[Authorize(Roles = "Administrador")]
public sealed class UsuariosModel(
    ArtSpotOpsDbContext db,
    IPasswordHasher<UsuarioApp> passwordHasher) : PageModel
{
    public IReadOnlyList<UsuarioApp> Usuarios { get; private set; } = [];
    public long CurrentUserId =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [BindProperty]
    public CreateInput NewUser { get; set; } = new();

    [BindProperty]
    public ResetPasswordInput ResetPassword { get; set; } = new();

    [TempData]
    public string? SuccessMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadUsersAsync(cancellationToken);

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadUsersAsync(cancellationToken);
            return Page();
        }

        var email = NewUser.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Usuarios.AnyAsync(item => item.EmailNormalizado == normalizedEmail,
                cancellationToken))
        {
            ModelState.AddModelError("NewUser.Email", "Ya existe un usuario con este email.");
            await LoadUsersAsync(cancellationToken);
            return Page();
        }

        var user = new UsuarioApp
        {
            Nombre = NewUser.Nombre.Trim(),
            Email = email,
            EmailNormalizado = normalizedEmail,
            Activo = true,
            EsAdministrador = NewUser.EsAdministrador,
            CreadoAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, NewUser.Password);
        db.Usuarios.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = "Usuario creado correctamente.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleActiveAsync(
        long id, CancellationToken cancellationToken)
    {
        if (id == CurrentUserId)
        {
            SuccessMessage = "No podés desactivar tu propio usuario.";
            return RedirectToPage();
        }

        var user = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == id,
            cancellationToken);
        if (user is null) return NotFound();
        user.Activo = !user.Activo;
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = user.Activo ? "Usuario activado." : "Usuario desactivado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAdminAsync(
        long id, CancellationToken cancellationToken)
    {
        if (id == CurrentUserId)
        {
            SuccessMessage = "No podés quitarte tu propio permiso de administrador.";
            return RedirectToPage();
        }

        var user = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == id,
            cancellationToken);
        if (user is null) return NotFound();
        user.EsAdministrador = !user.EsAdministrador;
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = user.EsAdministrador
            ? "Permiso de administrador otorgado."
            : "Permiso de administrador retirado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(
        CancellationToken cancellationToken)
    {
        if (ResetPassword.Id <= 0 ||
            string.IsNullOrWhiteSpace(ResetPassword.Password) ||
            ResetPassword.Password.Length < 8)
        {
            SuccessMessage = "La contraseña debe tener al menos 8 caracteres.";
            return RedirectToPage();
        }

        var user = await db.Usuarios.FirstOrDefaultAsync(
            item => item.Id == ResetPassword.Id, cancellationToken);
        if (user is null) return NotFound();
        user.PasswordHash = passwordHasher.HashPassword(user, ResetPassword.Password);
        await db.SaveChangesAsync(cancellationToken);
        SuccessMessage = $"Contraseña de {user.Nombre} actualizada.";
        return RedirectToPage();
    }

    private async Task LoadUsersAsync(CancellationToken cancellationToken)
    {
        Usuarios = await db.Usuarios.AsNoTracking()
            .OrderByDescending(item => item.Activo)
            .ThenBy(item => item.Nombre)
            .ToListAsync(cancellationToken);
    }

    public sealed class CreateInput
    {
        [Required(ErrorMessage = "Ingresá el nombre.")]
        [StringLength(120)]
        public string Nombre { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá el email.")]
        [EmailAddress(ErrorMessage = "El email no es válido.")]
        [StringLength(160)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresá una contraseña temporal.")]
        [MinLength(8, ErrorMessage = "Usá al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool EsAdministrador { get; set; }
    }

    public sealed class ResetPasswordInput
    {
        public long Id { get; set; }

        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
