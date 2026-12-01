using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

namespace VetCitas.Web.Controllers;

[Authorize(Roles = Roles.Administrador)]
public class DashboardController(IReporteService reportes) : Controller
{
    public async Task<IActionResult> Index() => View(await reportes.DashboardAsync());
}

/// <summary>Catálogo de servicios (solo administrador). El CRUD simple usa el DbContext directamente.</summary>
[Authorize(Roles = Roles.Administrador)]
public class ServiciosController(AppDbContext db, IMapper mapper) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Servicios.OrderByDescending(s => s.Activo).ThenBy(s => s.Nombre)
            .ProjectTo<ServicioDto>(mapper.ConfigurationProvider).ToListAsync());

    public IActionResult Crear() => View(new ServicioFormDto());

    [HttpPost]
    public async Task<IActionResult> Crear(ServicioFormDto dto)
    {
        if (await db.Servicios.AnyAsync(s => s.Nombre == dto.Nombre))
            ModelState.AddModelError(nameof(dto.Nombre), "Ya existe un servicio con ese nombre.");
        if (!ModelState.IsValid) return View(dto);

        db.Servicios.Add(mapper.Map<Servicio>(dto));
        await db.SaveChangesAsync();
        TempData["Ok"] = "Servicio creado.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Editar(int id)
    {
        var servicio = await db.Servicios.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        return servicio is null ? NotFound() : View(mapper.Map<ServicioFormDto>(servicio));
    }

    [HttpPost]
    public async Task<IActionResult> Editar(ServicioFormDto dto)
    {
        if (await db.Servicios.AnyAsync(s => s.Nombre == dto.Nombre && s.Id != dto.Id))
            ModelState.AddModelError(nameof(dto.Nombre), "Ya existe un servicio con ese nombre.");
        if (!ModelState.IsValid) return View(dto);

        var servicio = await db.Servicios.FindAsync(dto.Id);
        if (servicio is null) return NotFound();

        mapper.Map(dto, servicio);
        await db.SaveChangesAsync();
        TempData["Ok"] = "Servicio actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstado(int id)
    {
        var servicio = await db.Servicios.FindAsync(id);
        if (servicio is null) return NotFound();

        // Se desactiva en vez de borrar: las citas antiguas siguen apuntando a este servicio.
        servicio.Activo = !servicio.Activo;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}

[Authorize(Roles = Roles.Administrador)]
public class VeterinariosController(AppDbContext db, IMapper mapper, UserManager<Usuario> usuarios) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Veterinarios.OrderByDescending(v => v.Activo).ThenBy(v => v.Usuario.NombreCompleto)
            .ProjectTo<VeterinarioDto>(mapper.ConfigurationProvider).ToListAsync());

    public IActionResult Crear() => View(new VeterinarioCrearDto());

    [HttpPost]
    public async Task<IActionResult> Crear(VeterinarioCrearDto dto)
    {
        if (await db.Veterinarios.AnyAsync(v => v.Colegiatura == dto.Colegiatura))
            ModelState.AddModelError(nameof(dto.Colegiatura), "Esa colegiatura ya está registrada.");
        if (!ModelState.IsValid) return View(dto);

        var usuario = new Usuario
        {
            UserName = dto.Email.Trim(), Email = dto.Email.Trim(), EmailConfirmed = true,
            NombreCompleto = dto.NombreCompleto.Trim(), Activo = true
        };
        var resultado = await usuarios.CreateAsync(usuario, dto.Password);
        if (!resultado.Succeeded)
        {
            ModelState.AddModelError(string.Empty,
                "No se pudo crear el usuario: el correo ya existe o la contraseña no cumple los requisitos (8+ caracteres, mayúscula, minúscula y número).");
            return View(dto);
        }

        await usuarios.AddToRoleAsync(usuario, Roles.Veterinario);

        var veterinario = mapper.Map<Veterinario>(dto);
        veterinario.UsuarioId = usuario.Id;
        db.Veterinarios.Add(veterinario);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Si falla el perfil se elimina el usuario recién creado para no dejar datos a medias.
            await usuarios.DeleteAsync(usuario);
            ModelState.AddModelError(string.Empty, "No se pudo registrar al veterinario.");
            return View(dto);
        }

        TempData["Ok"] = "Veterinario registrado.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Editar(int id)
    {
        var vet = await db.Veterinarios.AsNoTracking().Include(v => v.Usuario).FirstOrDefaultAsync(v => v.Id == id);
        return vet is null ? NotFound() : View(mapper.Map<VeterinarioEditarDto>(vet));
    }

    [HttpPost]
    public async Task<IActionResult> Editar(VeterinarioEditarDto dto)
    {
        if (await db.Veterinarios.AnyAsync(v => v.Colegiatura == dto.Colegiatura && v.Id != dto.Id))
            ModelState.AddModelError(nameof(dto.Colegiatura), "Esa colegiatura ya está registrada.");
        if (!ModelState.IsValid) return View(dto);

        var vet = await db.Veterinarios.Include(v => v.Usuario).FirstOrDefaultAsync(v => v.Id == dto.Id);
        if (vet is null) return NotFound();

        mapper.Map(dto, vet);
        vet.Usuario.NombreCompleto = dto.NombreCompleto.Trim();
        await db.SaveChangesAsync();
        TempData["Ok"] = "Veterinario actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstado(int id)
    {
        var vet = await db.Veterinarios.Include(v => v.Usuario).FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        vet.Activo = !vet.Activo;
        vet.Usuario.Activo = vet.Activo;
        // Cambiar el security stamp cierra sus sesiones abiertas.
        await usuarios.UpdateSecurityStampAsync(vet.Usuario);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Gestión de usuarios y roles (solo administrador).</summary>
[Authorize(Roles = Roles.Administrador)]
public class UsuariosController(AppDbContext db, IMapper mapper, UserManager<Usuario> usuarios) : Controller
{
    public async Task<IActionResult> Index()
    {
        var lista = await db.Users.OrderBy(u => u.NombreCompleto)
            .ProjectTo<UsuarioDto>(mapper.ConfigurationProvider).ToListAsync();

        // Un usuario tiene un solo rol en este sistema; se arma un diccionario para no consultar por cada fila.
        var roles = await (from ur in db.UserRoles
                           join r in db.Roles on ur.RoleId equals r.Id
                           select new { ur.UserId, Rol = r.Name }).ToListAsync();
        foreach (var u in lista)
            u.Rol = roles.FirstOrDefault(x => x.UserId == u.Id)?.Rol ?? "-";

        ViewData["YoId"] = usuarios.GetUserId(User);
        return View(lista);
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstado(string id)
    {
        // Un administrador no puede desactivarse a sí mismo (se quedaría sin acceso).
        if (id == usuarios.GetUserId(User))
        {
            TempData["Error"] = "No puedes desactivar tu propia cuenta.";
            return RedirectToAction(nameof(Index));
        }

        var usuario = await usuarios.FindByIdAsync(id);
        if (usuario is null) return NotFound();

        usuario.Activo = !usuario.Activo;
        await usuarios.UpdateAsync(usuario);
        await usuarios.UpdateSecurityStampAsync(usuario); // expulsa la sesión que tuviera abierta
        TempData["Ok"] = "Estado actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarRol(string id, string rol)
    {
        // Solo se alterna entre Administrador y Cliente. El rol Veterinario se asigna creando el perfil profesional.
        if (rol is not (Roles.Administrador or Roles.Cliente))
            return BadRequest();

        if (id == usuarios.GetUserId(User))
        {
            TempData["Error"] = "No puedes cambiar tu propio rol.";
            return RedirectToAction(nameof(Index));
        }

        var usuario = await usuarios.FindByIdAsync(id);
        if (usuario is null) return NotFound();
        if (await usuarios.IsInRoleAsync(usuario, Roles.Veterinario))
        {
            TempData["Error"] = "El rol de un veterinario se gestiona desde la sección Veterinarios.";
            return RedirectToAction(nameof(Index));
        }

        await usuarios.RemoveFromRolesAsync(usuario, Roles.Todos);
        await usuarios.AddToRoleAsync(usuario, rol);
        await usuarios.UpdateSecurityStampAsync(usuario);
        TempData["Ok"] = $"{usuario.NombreCompleto} ahora es {rol}.";
        return RedirectToAction(nameof(Index));
    }
}
