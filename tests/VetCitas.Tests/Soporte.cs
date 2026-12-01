using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Mapping;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

namespace VetCitas.Tests;

/// <summary>Reloj controlable: las pruebas fijan "ahora" para que no dependan de la fecha real.</summary>
public class RelojFalso : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero); // martes 1-dic 10:00 hora de Lima
    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>
/// Entorno de prueba: base SQLite en memoria (rápida, aislada por prueba) con datos mínimos
/// y los servicios reales conectados igual que en Program.cs.
/// </summary>
public sealed class Entorno : IDisposable
{
    private readonly SqliteConnection _conexion = new("DataSource=:memory:");
    public RelojFalso Tiempo { get; } = new();
    public IMapper Mapper { get; }
    public IReloj Reloj { get; }
    public IOptions<ClinicaOptions> Opciones { get; } = Options.Create(new ClinicaOptions());

    public int MascotaId { get; private set; }
    public int Mascota2Id { get; private set; }
    public int VeterinarioId { get; private set; }
    public int ServicioId { get; private set; }       // 30 min
    public int ServicioLargoId { get; private set; }  // 60 min

    public const string ClienteId = "cliente-1";
    public const string OtroClienteId = "cliente-2";
    public const string VetUsuarioId = "vet-1";

    public UsuarioActual Cliente => new(ClienteId, false, false);
    public UsuarioActual OtroCliente => new(OtroClienteId, false, false);
    public UsuarioActual Admin => new("admin-1", true, false);
    public UsuarioActual Vet => new(VetUsuarioId, false, true);

    public Entorno()
    {
        _conexion.Open();
        Mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        Reloj = new RelojClinica(Tiempo, Opciones);

        using var db = NuevoContexto();
        db.Database.EnsureCreated();

        var cliente = new Usuario { Id = ClienteId, UserName = "c1", NombreCompleto = "Cliente Uno" };
        var otro = new Usuario { Id = OtroClienteId, UserName = "c2", NombreCompleto = "Cliente Dos" };
        var vetUsuario = new Usuario { Id = VetUsuarioId, UserName = "v1", NombreCompleto = "Dra. Vet" };
        var vet = new Veterinario { Usuario = vetUsuario, Especialidad = "General", Colegiatura = "X-1" };
        var m1 = new Mascota { Nombre = "Max", Especie = Especie.Perro, Propietario = cliente };
        var m2 = new Mascota { Nombre = "Luna", Especie = Especie.Gato, Propietario = cliente };
        var s1 = new Servicio { Nombre = "Consulta", DuracionMinutos = 30, Precio = 50 };
        var s2 = new Servicio { Nombre = "Baño", DuracionMinutos = 60, Precio = 60 };
        db.AddRange(cliente, otro, vetUsuario, vet, m1, m2, s1, s2);
        db.SaveChanges();

        MascotaId = m1.Id; Mascota2Id = m2.Id; VeterinarioId = vet.Id; ServicioId = s1.Id; ServicioLargoId = s2.Id;
    }

    public AppDbContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);

    public CitaService NuevoCitaService(AppDbContext db) => new(db, Mapper, Reloj, Opciones);

    public PagoService NuevoPagoService(AppDbContext db) =>
        new(db, Mapper, new PasarelaPagoSimulada(Reloj), Reloj);

    /// <summary>Miércoles 2-dic-2026 a la hora indicada (es futuro respecto al reloj falso).</summary>
    public static DateOnly Miercoles => new(2026, 12, 2);

    public void Dispose() => _conexion.Dispose();
}
