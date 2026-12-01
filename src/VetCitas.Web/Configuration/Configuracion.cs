using System.ComponentModel.DataAnnotations;

namespace VetCitas.Web.Configuration;

public static class Roles
{
    public const string Administrador = "Administrador";
    public const string Veterinario = "Veterinario";
    public const string Cliente = "Cliente";

    // Combinaciones usadas en [Authorize(Roles = ...)]
    public const string AdminOCliente = Administrador + "," + Cliente;
    public const string AdminOVeterinario = Administrador + "," + Veterinario;

    public static readonly string[] Todos = [Administrador, Veterinario, Cliente];
}

/// <summary>Sección "Clinica". Se puede sobrescribir con variables de entorno (Clinica__HoraApertura).</summary>
public class ClinicaOptions
{
    public const string Seccion = "Clinica";

    [Required]
    public string ZonaHoraria { get; set; } = "America/Lima";

    [Required]
    public string Cultura { get; set; } = "es-PE";

    [Range(0, 23)]
    public int HoraApertura { get; set; } = 9;

    [Range(1, 23)]
    public int HoraCierre { get; set; } = 18;

    /// <summary>Cada cuántos minutos puede empezar una cita.</summary>
    [Range(5, 120)]
    public int IntervaloMinutos { get; set; } = 30;
}

/// <summary>Sección "Seed": datos iniciales. Las contraseñas llegan solo por variables de entorno o user-secrets.</summary>
public class SeedOptions
{
    public const string Seccion = "Seed";

    public string AdminEmail { get; set; } = "admin@vetcitas.test";
    public string? AdminPassword { get; set; }
    public bool DatosDemo { get; set; }
    public string? DemoPassword { get; set; }
}
