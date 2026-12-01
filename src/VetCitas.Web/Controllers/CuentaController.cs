using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetCitas.Web.Configuration;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Controllers;

/// <summary>Inicio de sesión, registro y cierre de sesión.</summary>
[AllowAnonymous]
public class CuentaController(UserManager<Usuario> usuarios, SignInManager<Usuario> sesion, ILogger<CuentaController> log)
    : Controller
{
    private const string ErrorCredenciales = "Correo o contraseña incorrectos.";

    [HttpGet]
    public IActionResult Ingresar(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        ViewData["ReturnUrl"] = returnUrl;
        return View(new IngresarDto());
    }

    [HttpPost]
    public async Task<IActionResult> Ingresar(IngresarDto dto, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(dto);

        var usuario = await usuarios.FindByEmailAsync(dto.Email);

        // Mismo mensaje si el correo no existe, está desactivado o la clave es errónea:
        // así no se le revela a un atacante qué correos están registrados.
        if (usuario is null || !usuario.Activo)
        {
            ModelState.AddModelError(string.Empty, ErrorCredenciales);
            return View(dto);
        }

        // lockoutOnFailure: cuenta los intentos fallidos y bloquea la cuenta temporalmente al llegar al límite.
        var resultado = await sesion.PasswordSignInAsync(usuario, dto.Password, dto.Recordarme, lockoutOnFailure: true);
        if (resultado.Succeeded)
        {
            log.LogInformation("Inicio de sesión de {Email}", usuario.Email);
            return await RedirigirTrasIngresarAsync(usuario, returnUrl);
        }

        ModelState.AddModelError(string.Empty, resultado.IsLockedOut
            ? "Demasiados intentos fallidos. Espera unos minutos e inténtalo de nuevo."
            : ErrorCredenciales);
        return View(dto);
    }

    [HttpGet]
    public IActionResult Registrarse() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegistroDto());

    [HttpPost]
    public async Task<IActionResult> Registrarse(RegistroDto dto)
    {
        if (!ModelState.IsValid) return View(dto);

        var usuario = new Usuario
        {
            UserName = dto.Email.Trim(),
            Email = dto.Email.Trim(),
            NombreCompleto = dto.NombreCompleto.Trim(),
            PhoneNumber = dto.Telefono,
            Activo = true
        };

        var resultado = await usuarios.CreateAsync(usuario, dto.Password);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, Traducir(error));
            return View(dto);
        }

        // El rol lo decide el servidor, nunca el formulario: quien se registra solo puede ser Cliente.
        // (Si el rol viniera en el formulario, cualquiera podría hacerse administrador editando la petición.)
        await usuarios.AddToRoleAsync(usuario, Roles.Cliente);
        await sesion.SignInAsync(usuario, isPersistent: false);

        TempData["Ok"] = "¡Cuenta creada! Registra a tu primera mascota para reservar una cita.";
        return RedirectToAction("Crear", "Mascotas");
    }

    [HttpPost] // POST + token antifalsificación: un enlace malicioso no puede cerrarte la sesión
    public async Task<IActionResult> Salir()
    {
        await sesion.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccesoDenegado() => View();

    private async Task<IActionResult> RedirigirTrasIngresarAsync(Usuario usuario, string? returnUrl)
    {
        // Solo se acepta una URL de retorno local: evita que alguien arme un enlace que, tras iniciar sesión,
        // te mande a un sitio falso ("open redirect").
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return await usuarios.IsInRoleAsync(usuario, Roles.Administrador)
            ? RedirectToAction("Index", "Dashboard")
            : RedirectToAction("Index", "Citas");
    }

    /// <summary>Identity devuelve los errores en inglés; aquí se muestran en español.</summary>
    private static string Traducir(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Ya existe una cuenta con ese correo.",
        "PasswordTooShort" => "La contraseña debe tener al menos 8 caracteres.",
        "PasswordRequiresDigit" => "La contraseña debe incluir al menos un número.",
        "PasswordRequiresUpper" => "La contraseña debe incluir al menos una mayúscula.",
        "PasswordRequiresLower" => "La contraseña debe incluir al menos una minúscula.",
        "InvalidEmail" => "El correo no es válido.",
        _ => "No se pudo completar el registro."
    };
}
