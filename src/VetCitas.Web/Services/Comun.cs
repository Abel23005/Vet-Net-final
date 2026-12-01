using System.Security.Claims;
using Microsoft.Extensions.Options;
using VetCitas.Web.Configuration;

namespace VetCitas.Web.Services;

/// <summary>Respuesta de una operación de negocio: éxito, o un mensaje de error listo para mostrar al usuario.</summary>
public record Resultado(bool Ok, string? Error = null, int Id = 0)
{
    public static Resultado Exito(int id = 0) => new(true, null, id);
    public static Resultado Fallo(string error) => new(false, error);
}

/// <summary>
/// Identidad de quien hace la petición. Los servicios la reciben en cada método para filtrar los datos
/// por dueño/rol: así la regla "un cliente solo ve lo suyo" vive en un único lugar y no depende de cada vista.
/// </summary>
public record UsuarioActual(string Id, bool EsAdmin, bool EsVeterinario)
{
    public bool EsCliente => !EsAdmin && !EsVeterinario;

    public static UsuarioActual Desde(ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
        user.IsInRole(Roles.Administrador),
        user.IsInRole(Roles.Veterinario));
}

public interface IReloj
{
    /// <summary>Hora actual en la zona horaria de la clínica.</summary>
    DateTime Ahora { get; }
}

/// <summary>
/// El servidor en la nube trabaja en UTC, pero las citas se agendan en hora local de la clínica.
/// Centralizar la conversión evita errores de "hora corrida" y permite simular el tiempo en las pruebas (TimeProvider).
/// </summary>
public class RelojClinica(TimeProvider tiempo, IOptions<ClinicaOptions> opciones) : IReloj
{
    private readonly TimeZoneInfo _zona = TimeZoneInfo.FindSystemTimeZoneById(opciones.Value.ZonaHoraria);

    public DateTime Ahora => TimeZoneInfo.ConvertTime(tiempo.GetUtcNow(), _zona).DateTime;
}
