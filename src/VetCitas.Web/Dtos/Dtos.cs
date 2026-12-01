using System.ComponentModel.DataAnnotations;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Dtos;

// ===================== Cuenta =====================

public class IngresarDto
{
    [Required(ErrorMessage = "Ingresa tu correo.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa tu contraseña.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Mantener la sesión iniciada")]
    public bool Recordarme { get; set; }
}

public class RegistroDto
{
    [Required(ErrorMessage = "Ingresa tu nombre.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre completo")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa tu correo.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(256)]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa tu teléfono.")]
    [RegularExpression(@"^\+?\d{7,15}$", ErrorMessage = "Usa solo dígitos (7 a 15).")]
    [Display(Name = "Teléfono")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "Crea una contraseña.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repite la contraseña.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmar contraseña")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class UsuarioDto
{
    public string Id { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
    public string Rol { get; set; } = string.Empty;
}

// ===================== Mascotas =====================

public class MascotaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public Especie Especie { get; set; }
    public string? Raza { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public bool Activo { get; set; }
    public string PropietarioNombre { get; set; } = string.Empty;
}

public class MascotaFormDto : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresa el nombre.")]
    [StringLength(60, ErrorMessage = "Máximo {1} caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Selecciona la especie.")]
    public Especie? Especie { get; set; }

    [StringLength(60, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Raza { get; set; }

    [Display(Name = "Fecha de nacimiento")]
    [DataType(DataType.Date)]
    public DateOnly? FechaNacimiento { get; set; }

    /// <summary>Solo lo usa el administrador; para un cliente se ignora.</summary>
    [Display(Name = "Propietario")]
    public string? PropietarioId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaNacimiento is { } fecha &&
            (fecha > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) || fecha.Year < 1980))
        {
            yield return new ValidationResult("La fecha de nacimiento no es válida.", [nameof(FechaNacimiento)]);
        }
    }
}

public class HistorialMascotaDto
{
    public MascotaDto Mascota { get; set; } = new();
    public List<CitaDto> Atenciones { get; set; } = [];
}

// ===================== Catálogo =====================

public class ServicioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public int DuracionMinutos { get; set; }
    public decimal Precio { get; set; }
    public bool Activo { get; set; }
}

public class ServicioFormDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresa el nombre.")]
    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Display(Name = "Descripción")]
    [StringLength(250, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Descripcion { get; set; }

    [Display(Name = "Duración (minutos)")]
    [Range(15, 240, ErrorMessage = "La duración debe estar entre {1} y {2} minutos.")]
    public int DuracionMinutos { get; set; } = 30;

    [Range(1, 10000, ErrorMessage = "El precio debe estar entre {1} y {2}.")]
    public decimal Precio { get; set; }
}

public class VeterinarioDto
{
    public int Id { get; set; }
    public string UsuarioNombreCompleto { get; set; } = string.Empty;
    public string UsuarioEmail { get; set; } = string.Empty;
    public string Especialidad { get; set; } = string.Empty;
    public string Colegiatura { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

public class VeterinarioEditarDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresa el nombre.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre completo")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa la especialidad.")]
    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    public string Especialidad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa la colegiatura.")]
    [StringLength(20, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "N.º de colegiatura")]
    public string Colegiatura { get; set; } = string.Empty;
}

public class VeterinarioCrearDto : VeterinarioEditarDto
{
    [Required(ErrorMessage = "Ingresa el correo.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Asigna una contraseña temporal.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña temporal")]
    public string Password { get; set; } = string.Empty;
}

// ===================== Citas =====================

public class CitaDto
{
    public int Id { get; set; }
    public int MascotaId { get; set; }
    public string MascotaNombre { get; set; } = string.Empty;
    public string MascotaPropietarioNombreCompleto { get; set; } = string.Empty;
    public string VeterinarioUsuarioNombreCompleto { get; set; } = string.Empty;
    public string ServicioNombre { get; set; } = string.Empty;
    public DateTime Inicio { get; set; }
    public DateTime Fin { get; set; }
    public EstadoCita Estado { get; set; }
    public decimal Precio { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public string? Diagnostico { get; set; }
    public bool Pagada { get; set; }
}

public class CitaCrearDto
{
    [Required(ErrorMessage = "Selecciona la mascota.")]
    [Display(Name = "Mascota")]
    public int? MascotaId { get; set; }

    [Required(ErrorMessage = "Selecciona el servicio.")]
    [Display(Name = "Servicio")]
    public int? ServicioId { get; set; }

    [Required(ErrorMessage = "Selecciona el veterinario.")]
    [Display(Name = "Veterinario")]
    public int? VeterinarioId { get; set; }

    [Required(ErrorMessage = "Selecciona la fecha.")]
    [DataType(DataType.Date)]
    public DateOnly? Fecha { get; set; }

    [Required(ErrorMessage = "Selecciona un horario disponible.")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "El horario no es válido.")]
    public string? Hora { get; set; }

    [Required(ErrorMessage = "Describe el motivo de la consulta.")]
    [StringLength(250, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre {2} y {1} caracteres.")]
    public string Motivo { get; set; } = string.Empty;
}

public class AtenderCitaDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Registra el diagnóstico.")]
    [StringLength(1000, MinimumLength = 5, ErrorMessage = "El diagnóstico debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Diagnóstico y tratamiento")]
    public string Diagnostico { get; set; } = string.Empty;
}

public class FiltroCitasDto
{
    public EstadoCita? Estado { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? Fecha { get; set; }

    public int Pagina { get; set; } = 1;
}

public record Paginado<T>(IReadOnlyList<T> Elementos, int Pagina, int TotalPaginas, int Total);

// ===================== Pagos =====================

public class PagoDto
{
    public int Id { get; set; }
    public decimal Monto { get; set; }
    public EstadoPago Estado { get; set; }
    public string Referencia { get; set; } = string.Empty;
    public string UltimosCuatro { get; set; } = string.Empty;
    public string? Mensaje { get; set; }
    public DateTime Fecha { get; set; }
}

public class TarjetaDto
{
    public int CitaId { get; set; }

    [Required(ErrorMessage = "Ingresa el nombre del titular.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Titular")]
    public string Titular { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el número de tarjeta.")]
    [RegularExpression(@"^[\d ]{13,23}$", ErrorMessage = "El número de tarjeta no es válido.")]
    [Display(Name = "Número de tarjeta")]
    public string Numero { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el vencimiento.")]
    [RegularExpression(@"^(0[1-9]|1[0-2])/\d{2}$", ErrorMessage = "Usa el formato MM/AA.")]
    [Display(Name = "Vencimiento (MM/AA)")]
    public string Vencimiento { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresa el CVV.")]
    [RegularExpression(@"^\d{3,4}$", ErrorMessage = "El CVV tiene 3 o 4 dígitos.")]
    [Display(Name = "CVV")]
    public string Cvv { get; set; } = string.Empty;
}

public class PagarViewDto
{
    public CitaDto Cita { get; set; } = new();
    public TarjetaDto Tarjeta { get; set; } = new();
}

// ===================== Dashboard =====================

public record Serie(IReadOnlyList<string> Etiquetas, IReadOnlyList<decimal> Valores);

public class DashboardDto
{
    public int CitasHoy { get; set; }
    public int Clientes { get; set; }
    public int Mascotas { get; set; }
    public decimal IngresosMes { get; set; }
    public Serie CitasPorEstado { get; set; } = new([], []);
    public Serie IngresosPorMes { get; set; } = new([], []);
    public Serie ServiciosMasSolicitados { get; set; } = new([], []);
}
