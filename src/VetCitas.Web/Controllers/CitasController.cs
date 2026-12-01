using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetCitas.Web.Configuration;
using VetCitas.Web.Dtos;
using VetCitas.Web.Services;

namespace VetCitas.Web.Controllers;

/// <summary>
/// Citas. Cualquier usuario con sesión entra, pero cada acción limita el rol y el servicio
/// filtra los datos: un cliente solo ve sus citas, un veterinario solo su agenda.
/// </summary>
public class CitasController(ICitaService citas, IMascotaService mascotas, ICatalogoService catalogo, IPagoService pagos)
    : Controller
{
    private UsuarioActual Actual => UsuarioActual.Desde(User);

    public async Task<IActionResult> Index([FromQuery] FiltroCitasDto filtro)
    {
        ViewData["Filtro"] = filtro;
        return View(await citas.ListarAsync(Actual, filtro));
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var cita = await citas.ObtenerAsync(id, Actual);
        if (cita is null) return NotFound();

        ViewData["Pagos"] = await pagos.ListarDeCitaAsync(id, Actual);
        return View(cita);
    }

    // ---------- Reservar ----------

    [Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Crear()
    {
        if ((await mascotas.ListarActivasAsync(Actual)).Count == 0)
        {
            TempData["Error"] = "Primero registra una mascota para poder reservar una cita.";
            return RedirectToAction("Crear", "Mascotas");
        }

        await CargarListasAsync();
        return View(new CitaCrearDto());
    }

    [HttpPost, Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Crear(CitaCrearDto dto)
    {
        if (ModelState.IsValid)
        {
            var resultado = await citas.CrearAsync(dto, Actual);
            if (resultado.Ok)
            {
                TempData["Ok"] = "Cita reservada. Págala para dejarla confirmada.";
                return RedirectToAction(nameof(Detalle), new { id = resultado.Id });
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
        }

        await CargarListasAsync();
        return View(dto);
    }

    /// <summary>
    /// Endpoint JSON que consume el JavaScript del formulario (fetch): devuelve las horas libres
    /// para el veterinario, servicio y fecha elegidos, sin recargar la página.
    /// </summary>
    [Authorize(Roles = Roles.AdminOCliente)]
    public async Task<IActionResult> Horarios(int veterinarioId, int servicioId, DateOnly fecha) =>
        Json(await citas.HorariosDisponiblesAsync(veterinarioId, servicioId, fecha));

    // ---------- Cambios de estado (siempre POST: modifican datos) ----------

    [HttpPost, Authorize(Roles = Roles.AdminOVeterinario)]
    public async Task<IActionResult> Confirmar(int id) =>
        Responder(await citas.ConfirmarAsync(id, Actual), "Cita confirmada.", id);

    [HttpPost]
    public async Task<IActionResult> Cancelar(int id) =>
        Responder(await citas.CancelarAsync(id, Actual), "La cita fue cancelada.", id);

    [Authorize(Roles = Roles.AdminOVeterinario)]
    public async Task<IActionResult> Atender(int id)
    {
        var cita = await citas.ObtenerAsync(id, Actual);
        if (cita is null) return NotFound();

        ViewData["Cita"] = cita;
        return View(new AtenderCitaDto { Id = id });
    }

    [HttpPost, Authorize(Roles = Roles.AdminOVeterinario)]
    public async Task<IActionResult> Atender(AtenderCitaDto dto)
    {
        if (ModelState.IsValid)
        {
            var resultado = await citas.AtenderAsync(dto, Actual);
            if (resultado.Ok)
            {
                TempData["Ok"] = "Atención registrada.";
                return RedirectToAction(nameof(Detalle), new { id = dto.Id });
            }
            ModelState.AddModelError(string.Empty, resultado.Error!);
        }

        var cita = await citas.ObtenerAsync(dto.Id, Actual);
        if (cita is null) return NotFound();
        ViewData["Cita"] = cita;
        return View(dto);
    }

    private IActionResult Responder(Resultado resultado, string mensajeOk, int id)
    {
        if (resultado.Ok) TempData["Ok"] = mensajeOk;
        else TempData["Error"] = resultado.Error;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    private async Task CargarListasAsync()
    {
        ViewData["Mascotas"] = new SelectList(await mascotas.ListarActivasAsync(Actual), "Id", "Nombre");
        ViewData["Servicios"] = (await catalogo.ServiciosActivosAsync());
        ViewData["Veterinarios"] = new SelectList(await catalogo.VeterinariosActivosAsync(), "Id", "UsuarioNombreCompleto");
    }
}
