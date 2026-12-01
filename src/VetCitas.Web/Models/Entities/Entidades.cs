using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetCitas.Web.Models.Entities;

public enum EstadoCita { Pendiente, Confirmada, Atendida, Cancelada }

public enum EstadoPago { Aprobado, Rechazado, Reembolsado }

public enum Especie { Perro, Gato, Ave, Conejo, Otro }

/// <summary>Usuario del sistema. Hereda de IdentityUser: correo, hash de contraseña, bloqueo, etc.</summary>
public class Usuario : IdentityUser
{
    [Required, StringLength(100)]
    public string NombreCompleto { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;

    public ICollection<Mascota> Mascotas { get; set; } = new List<Mascota>();

    /// <summary>Solo tiene valor si el usuario tiene el rol Veterinario.</summary>
    public Veterinario? PerfilVeterinario { get; set; }
}

public class Mascota
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Nombre { get; set; } = string.Empty;

    public Especie Especie { get; set; }

    [StringLength(60)]
    public string? Raza { get; set; }

    public DateOnly? FechaNacimiento { get; set; }

    /// <summary>Borrado lógico: no se elimina para conservar el historial clínico.</summary>
    public bool Activo { get; set; } = true;

    [Required]
    public string PropietarioId { get; set; } = string.Empty;
    public Usuario Propietario { get; set; } = null!;

    public ICollection<Cita> Citas { get; set; } = new List<Cita>();
}

public class Veterinario
{
    public int Id { get; set; }

    [Required]
    public string UsuarioId { get; set; } = string.Empty;
    public Usuario Usuario { get; set; } = null!;

    [Required, StringLength(80)]
    public string Especialidad { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Colegiatura { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;

    public ICollection<Cita> Citas { get; set; } = new List<Cita>();
}

public class Servicio
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Descripcion { get; set; }

    [Range(15, 240)]
    public int DuracionMinutos { get; set; }

    public decimal Precio { get; set; }

    public bool Activo { get; set; } = true;

    public ICollection<Cita> Citas { get; set; } = new List<Cita>();
}

public class Cita
{
    public int Id { get; set; }

    public int MascotaId { get; set; }
    public Mascota Mascota { get; set; } = null!;

    public int VeterinarioId { get; set; }
    public Veterinario Veterinario { get; set; } = null!;

    public int ServicioId { get; set; }
    public Servicio Servicio { get; set; } = null!;

    /// <summary>Fecha y hora en la zona horaria de la clínica.</summary>
    public DateTime Inicio { get; set; }
    public DateTime Fin { get; set; }

    public EstadoCita Estado { get; set; } = EstadoCita.Pendiente;

    /// <summary>Copia del precio al reservar: cambiar la tarifa no altera citas ya creadas.</summary>
    public decimal Precio { get; set; }

    [Required, StringLength(250)]
    public string Motivo { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Diagnostico { get; set; }

    public DateTime CreadaEn { get; set; }

    public ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}

/// <summary>Intento de pago. Nunca se guarda el número completo de tarjeta ni el CVV.</summary>
public class Pago
{
    public int Id { get; set; }

    public int CitaId { get; set; }
    public Cita Cita { get; set; } = null!;

    public decimal Monto { get; set; }

    public EstadoPago Estado { get; set; }

    [Required, StringLength(40)]
    public string Referencia { get; set; } = string.Empty;

    [Required, StringLength(4)]
    public string UltimosCuatro { get; set; } = string.Empty;

    [StringLength(120)]
    public string? Mensaje { get; set; }

    public DateTime Fecha { get; set; }
}
