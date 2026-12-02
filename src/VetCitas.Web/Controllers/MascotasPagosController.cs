using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetCitas.Web.Configuration;
using VetCitas.Web.Dtos;
using VetCitas.Web.Services;

namespace VetCitas.Web.Controllers;

// Los atributos [Authorize] de clase y de acción se suman (AND), no se reemplazan. Por eso la clase solo exige
// sesión iniciada y cada acción declara su rol: así el historial puede abrirse también para el veterinario.
[Authorize]
public class MascotasController(IMascotaService mascotas, ICatalogoService catalogo) : Controller
{
    private UsuarioActual Actual => UsuarioActual.Desde(User);

    [Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Index() => View(await mascotas.ListarAsync(Actual));

    [Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Crear()
    {
        await CargarPropietariosAsync();
        return View(new MascotaFormDto());
    }

    [HttpPost, Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Crear(MascotaFormDto dto)
    {
        if (ModelState.IsValid)
        {
            var resultado = await mascotas.CrearAsync(dto, Actual);
            if (resultado.Ok)
            {
                TempData["Ok"] = $"{dto.Nombre} fue registrado.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
        }

        await CargarPropietariosAsync();
        return View(dto);
    }

    [Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Editar(int id)
    {
        var dto = await mascotas.ObtenerFormAsync(id, Actual);
        return dto is null ? NotFound() : View(dto);
    }

    [HttpPost, Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Editar(MascotaFormDto dto)
    {
        if (ModelState.IsValid)
        {
            var resultado = await mascotas.EditarAsync(dto, Actual);
            if (resultado.Ok)
            {
                TempData["Ok"] = "Datos actualizados.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
        }
        return View(dto);
    }

    [HttpPost, Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> CambiarEstado(int id)
    {
        var resultado = await mascotas.CambiarEstadoAsync(id, Actual);
        if (resultado.Ok) TempData["Ok"] = "Estado actualizado.";
        else TempData["Error"] = resultado.Error;
        return RedirectToAction(nameof(Index));
    }

    // El historial también lo ve el veterinario que atendió a la mascota; el servicio limita qué pacientes puede abrir.
    public async Task<IActionResult> Historial(int id)
    {
        var historial = await mascotas.HistorialAsync(id, Actual);
        return historial is null ? NotFound() : View(historial);
    }

    private async Task CargarPropietariosAsync()
    {
        // Solo el administrador elige propietario; el cliente siempre registra a su nombre.
        if (User.IsInRole(Roles.Administrador))
            ViewData["Propietarios"] = new SelectList(await catalogo.ClientesActivosAsync(), "Id", "NombreCompleto");
    }
}

[Authorize(Roles = Roles.AdminOCliente)]
public class PagosController(ICitaService citas, IPagoService pagos) : Controller
{
    private UsuarioActual Actual => UsuarioActual.Desde(User);

    public async Task<IActionResult> Pagar(int id)
    {
        var cita = await citas.ObtenerAsync(id, Actual);
        if (cita is null) return NotFound();
        if (cita.Pagada) { TempData["Error"] = "Esta cita ya fue pagada."; return RedirectToAction("Detalle", "Citas", new { id }); }

        return View(new PagarViewDto { Cita = cita, Tarjeta = new TarjetaDto { CitaId = id } });
    }

    [HttpPost]
    public async Task<IActionResult> Pagar(TarjetaDto tarjeta)
    {
        if (ModelState.IsValid)
        {
            var resultado = await pagos.PagarAsync(tarjeta, Actual);
            if (resultado.Ok)
            {
                TempData["Ok"] = "Pago aprobado. Tu cita quedó confirmada.";
                return RedirectToAction("Detalle", "Citas", new { id = tarjeta.CitaId });
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
        }

        var cita = await citas.ObtenerAsync(tarjeta.CitaId, Actual);
        if (cita is null) return NotFound();

        // Por seguridad nunca se devuelve el número de tarjeta ni el CVV a la vista tras un error.
        tarjeta.Numero = string.Empty;
        tarjeta.Cvv = string.Empty;
        ModelState.Remove("Tarjeta.Numero");
        ModelState.Remove("Tarjeta.Cvv");
        return View(new PagarViewDto { Cita = cita, Tarjeta = tarjeta });
    }
}
