using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCitas.Web.Configuration;
using VetCitas.Web.Services;

namespace VetCitas.Web.Controllers;

[AllowAnonymous] // la portada es pública: muestra los servicios y los accesos
public class HomeController(ICatalogoService catalogo) : Controller
{
    public async Task<IActionResult> Index() => View(await catalogo.ServiciosActivosAsync());

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? codigo)
    {
        ViewData["Codigo"] = codigo;
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }
}
