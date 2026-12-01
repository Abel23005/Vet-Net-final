using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using AutoMapper;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Mapping;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

namespace VetCitas.Tests;

/// <summary>
/// Prueba de concurrencia contra SQL Server REAL (SQLite no sirve: serializa todo y ocultaría el problema).
/// Se crea una base temporal, se lanzan varias reservas simultáneas del MISMO horario y debe ganar exactamente una.
/// Se omite sola si no hay SQL Server local (variable TEST_SQLSERVER o localhost con autenticación de Windows).
/// </summary>
public class ConcurrenciaSqlServerTests
{
    private static readonly string Servidor =
        Environment.GetEnvironmentVariable("TEST_SQLSERVER") ?? "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True";

    [SkippableFact]
    public async Task Varias_reservas_simultaneas_del_mismo_horario_solo_dejan_una_cita()
    {
        var nombreBd = "VetCitasTest_" + Guid.NewGuid().ToString("N")[..8];
        var cadena = $"{Servidor};Database={nombreBd}";

        DbContextOptions<AppDbContext> Opciones() => new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(cadena, o => o.EnableRetryOnFailure(3)).Options;

        try
        {
            await using (var inicial = new AppDbContext(Opciones()))
            {
                try { await inicial.Database.EnsureCreatedAsync(); }
                catch (Exception ex) { Skip.If(true, "No hay SQL Server disponible: " + ex.Message); }
            }

            // Datos mínimos
            int mascotaId, vetId, servicioId;
            await using (var db = new AppDbContext(Opciones()))
            {
                var dueno = new Usuario { Id = "c", UserName = "c", NombreCompleto = "Cliente" };
                var vetU = new Usuario { Id = "v", UserName = "v", NombreCompleto = "Vet" };
                var vet = new Veterinario { Usuario = vetU, Especialidad = "G", Colegiatura = "C-1" };
                var servicio = new Servicio { Nombre = "Consulta", DuracionMinutos = 30, Precio = 50 };
                // Una mascota por intento para que el cruce que se pruebe sea el del VETERINARIO, no el de la mascota.
                var mascotas = Enumerable.Range(1, 8).Select(i => new Mascota { Nombre = "M" + i, Especie = Especie.Perro, Propietario = dueno }).ToList();
                db.AddRange(dueno, vetU, vet, servicio);
                db.AddRange(mascotas);
                await db.SaveChangesAsync();
                mascotaId = mascotas[0].Id; vetId = vet.Id; servicioId = servicio.Id;
            }

            var tiempo = new RelojFalso();
            var opciones = Options.Create(new ClinicaOptions());
            var reloj = new RelojClinica(tiempo, opciones);
            var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
            var admin = new UsuarioActual("admin", true, false);

            // 8 reservas a la vez, cada una con su propio DbContext (como 8 usuarios distintos en 8 peticiones).
            var barrera = new TaskCompletionSource();
            var tareas = Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
            {
                await barrera.Task;
                await using var db = new AppDbContext(Opciones());
                var servicioCitas = new CitaService(db, mapper, reloj, opciones);
                return await servicioCitas.CrearAsync(new CitaCrearDto
                {
                    MascotaId = mascotaId + i, VeterinarioId = vetId, ServicioId = servicioId,
                    Fecha = Entorno.Miercoles, Hora = "10:00", Motivo = "Control de rutina"
                }, admin);
            })).ToList();

            barrera.SetResult();
            var resultados = await Task.WhenAll(tareas);

            await using var verificacion = new AppDbContext(Opciones());
            Assert.Equal(1, resultados.Count(r => r.Ok));
            Assert.Equal(1, await verificacion.Citas.CountAsync());
        }
        finally
        {
            await using var limpiar = new AppDbContext(Opciones());
            await limpiar.Database.EnsureDeletedAsync();
        }
    }
}
