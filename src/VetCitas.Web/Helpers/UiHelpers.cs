using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Helpers;

/// <summary>
/// Ayudantes de presentación para las vistas Razor: iconos, avatares y etiquetas visuales.
/// Solo generan HTML/CSS; no contienen reglas de negocio.
/// </summary>
public static class UiHelpers
{
    /// <summary>
    /// Dibuja un icono del sprite SVG (Views/Shared/_Iconos.cshtml). Hereda el color del texto (currentColor),
    /// así que cambia solo con el tema. Ejemplo: @Html.Icono("calendar").
    /// </summary>
    public static IHtmlContent Icono(this IHtmlHelper _, string nombre, string? clase = null)
    {
        var claseExtra = string.IsNullOrWhiteSpace(clase) ? "" : " " + HtmlEncoder.Default.Encode(clase);
        return new HtmlString(
            $"<svg class=\"ic{claseExtra}\" aria-hidden=\"true\" focusable=\"false\"><use href=\"#ic-{HtmlEncoder.Default.Encode(nombre)}\"></use></svg>");
    }

    /// <summary>Iniciales para el avatar: "María López Ruiz" → "ML".</summary>
    public static string Iniciales(string? nombre)
    {
        var partes = (nombre ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return partes.Length switch
        {
            0 => "?",
            1 => partes[0][..1].ToUpperInvariant(),
            _ => (partes[0][..1] + partes[1][..1]).ToUpperInvariant()
        };
    }

    /// <summary>
    /// Color de avatar estable por nombre (la misma persona siempre tiene el mismo color).
    /// Devuelve una clase CSS av-0 … av-5 definida en site.css.
    /// </summary>
    public static string ClaseAvatar(string? nombre)
    {
        var suma = (nombre ?? "").Aggregate(0, (acc, c) => acc + c);
        return "av-" + suma % 6;
    }

    /// <summary>Emoji de la especie para el avatar de la mascota.</summary>
    public static string EmojiEspecie(Especie especie) => especie switch
    {
        Especie.Perro => "🐶",
        Especie.Gato => "🐱",
        Especie.Ave => "🐦",
        Especie.Conejo => "🐰",
        _ => "🐾"
    };

    /// <summary>Clase CSS con el color suave de cada especie.</summary>
    public static string ClaseEspecie(Especie especie) => "esp-" + especie.ToString().ToLowerInvariant();

    /// <summary>Elige un icono para un servicio a partir de las palabras de su nombre.</summary>
    public static string IconoServicio(string? nombre)
    {
        var n = (nombre ?? "").ToLowerInvariant();
        if (n.Contains("vacun")) return "syringe";
        if (n.Contains("baño") || n.Contains("bano") || n.Contains("corte") || n.Contains("peluq")) return "scissors";
        if (n.Contains("desparas")) return "pill";
        if (n.Contains("ecograf") || n.Contains("rayos") || n.Contains("radiograf")) return "scan";
        if (n.Contains("cirug")) return "heart-pulse";
        if (n.Contains("consulta")) return "stethoscope";
        return "paw";
    }

    /// <summary>Edad legible de una mascota: "3 años", "8 meses" o "—".</summary>
    public static string Edad(DateOnly? nacimiento)
    {
        if (nacimiento is not { } fecha) return "—";
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var meses = (hoy.Year - fecha.Year) * 12 + hoy.Month - fecha.Month - (hoy.Day < fecha.Day ? 1 : 0);
        if (meses < 1) return "Recién nacida";
        if (meses < 12) return meses == 1 ? "1 mes" : $"{meses} meses";
        var años = meses / 12;
        return años == 1 ? "1 año" : $"{años} años";
    }

    /// <summary>Pone en mayúscula solo la primera letra ("martes 1 de diciembre" → "Martes 1 de diciembre").</summary>
    public static string PrimeraMayuscula(string? texto) =>
        string.IsNullOrEmpty(texto) ? "" : char.ToUpperInvariant(texto[0]) + texto[1..];

    /// <summary>Saludo según la hora del día.</summary>
    public static string Saludo(DateTime ahora) => ahora.Hour switch
    {
        < 12 => "Buenos días",
        < 19 => "Buenas tardes",
        _ => "Buenas noches"
    };

    /// <summary>Nombre para mostrar: el nombre completo de la sesión o, si falta, el correo.</summary>
    public static string NombreVisible(this System.Security.Claims.ClaimsPrincipal usuario) =>
        usuario.FindFirst("nombre_completo")?.Value is { Length: > 0 } nombre ? nombre : usuario.Identity?.Name ?? "";

    /// <summary>Primer nombre de un nombre completo.</summary>
    public static string PrimerNombre(string? nombre) =>
        (nombre ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
}
