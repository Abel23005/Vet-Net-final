using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetCitas.Web.Configuration;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

namespace VetCitas.Web.Data;

/// <summary>Crea la base de datos, los roles, el administrador y (opcional) datos de demostración.</summary>
public static class DbSeeder
{
    public static async Task InicializarAsync(IServiceProvider servicios)
    {
        var db = servicios.GetRequiredService<AppDbContext>();
        var log = servicios.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
        var opciones = servicios.GetRequiredService<IOptions<SeedOptions>>().Value;

        await db.Database.MigrateAsync();

        // Los roles son fijos: existen siempre, no dependen de datos de demostración.
        var roles = servicios.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in Roles.Todos)
            if (!await roles.RoleExistsAsync(rol))
                await roles.CreateAsync(new IdentityRole(rol));

        var usuarios = servicios.GetRequiredService<UserManager<Usuario>>();

        // La contraseña del administrador NUNCA está en el código: viene de una variable de entorno.
        if (string.IsNullOrWhiteSpace(opciones.AdminPassword))
        {
            log.LogWarning("Seed:AdminPassword no está definida: no se creó el usuario administrador.");
        }
        else
        {
            await CrearUsuarioAsync(usuarios, opciones.AdminEmail, "Administrador del Sistema", "999000111",
                opciones.AdminPassword, Roles.Administrador);
        }

        if (opciones.DatosDemo)
        {
            var clave = opciones.DemoPassword ?? opciones.AdminPassword;
            if (string.IsNullOrWhiteSpace(clave))
                log.LogWarning("Seed:DatosDemo está activo pero falta Seed:DemoPassword: se omiten los datos de demostración.");
            else if (!await db.Servicios.AnyAsync()) // solo se siembra una vez
                await SembrarDemoAsync(db, usuarios, servicios.GetRequiredService<IReloj>(), clave);
        }
    }

    private static async Task<Usuario?> CrearUsuarioAsync(UserManager<Usuario> usuarios, string email, string nombre,
        string telefono, string clave, string rol)
    {
        var existente = await usuarios.FindByEmailAsync(email);
        if (existente is not null) return existente;

        var usuario = new Usuario
        {
            UserName = email, Email = email, EmailConfirmed = true,
            NombreCompleto = nombre, PhoneNumber = telefono, Activo = true
        };
        var resultado = await usuarios.CreateAsync(usuario, clave);
        if (!resultado.Succeeded)
            throw new InvalidOperationException(
                $"No se pudo crear {email}: {string.Join("; ", resultado.Errors.Select(e => e.Description))}");

        await usuarios.AddToRoleAsync(usuario, rol);
        return usuario;
    }

    private static async Task SembrarDemoAsync(AppDbContext db, UserManager<Usuario> usuarios, IReloj reloj, string clave)
    {
        // ---- Servicios ----
        var servicios = new List<Servicio>
        {
            new() { Nombre = "Consulta general", Descripcion = "Revisión completa de salud y orientación.", DuracionMinutos = 30, Precio = 50 },
            new() { Nombre = "Vacunación", Descripcion = "Aplicación de vacunas del esquema anual.", DuracionMinutos = 30, Precio = 40 },
            new() { Nombre = "Baño y corte", Descripcion = "Baño medicado, corte de pelo y uñas.", DuracionMinutos = 60, Precio = 60 },
            new() { Nombre = "Desparasitación", Descripcion = "Tratamiento interno y externo contra parásitos.", DuracionMinutos = 30, Precio = 35 },
            new() { Nombre = "Ecografía", Descripcion = "Estudio por imágenes con informe del especialista.", DuracionMinutos = 60, Precio = 120 },
            new() { Nombre = "Cirugía menor", Descripcion = "Procedimientos quirúrgicos ambulatorios.", DuracionMinutos = 120, Precio = 350 }
        };
        db.Servicios.AddRange(servicios);

        // ---- Veterinarios (usuario con rol + perfil profesional) ----
        var datosVets = new[]
        {
            ("vet1@vetcitas.test", "Dra. Camila Rojas", "Medicina general", "CMVP-1001"),
            ("vet2@vetcitas.test", "Dr. Luis Paredes", "Cirugía", "CMVP-1002"),
            ("vet3@vetcitas.test", "Dra. Ana Torres", "Dermatología", "CMVP-1003")
        };
        var veterinarios = new List<Veterinario>();
        foreach (var (email, nombre, especialidad, colegiatura) in datosVets)
        {
            var u = (await CrearUsuarioAsync(usuarios, email, nombre, "987000000", clave, Roles.Veterinario))!;
            var v = new Veterinario { UsuarioId = u.Id, Especialidad = especialidad, Colegiatura = colegiatura };
            veterinarios.Add(v);
        }
        db.Veterinarios.AddRange(veterinarios);

        // ---- Clientes con sus mascotas ----
        var datosClientes = new[]
        {
            ("cliente1@vetcitas.test", "Carlos Mendoza", new[] { ("Max", Especie.Perro, "Labrador"), ("Luna", Especie.Gato, "Siamés") }),
            ("cliente2@vetcitas.test", "María Quispe", new[] { ("Rocky", Especie.Perro, "Bulldog"), ("Nube", Especie.Conejo, "Enano") }),
            ("cliente3@vetcitas.test", "Jorge Salazar", new[] { ("Toby", Especie.Perro, "Beagle"), ("Kiwi", Especie.Ave, "Periquito") }),
            ("cliente4@vetcitas.test", "Lucía Fernández", new[] { ("Mia", Especie.Gato, "Persa"), ("Zeus", Especie.Perro, "Pastor alemán") })
        };
        var mascotas = new List<Mascota>();
        var azar = new Random(2026); // semilla fija: los datos de demo son siempre los mismos
        foreach (var (email, nombre, susMascotas) in datosClientes)
        {
            var u = (await CrearUsuarioAsync(usuarios, email, nombre, "999111222", clave, Roles.Cliente))!;
            foreach (var (n, especie, raza) in susMascotas)
                mascotas.Add(new Mascota
                {
                    Nombre = n, Especie = especie, Raza = raza, PropietarioId = u.Id,
                    FechaNacimiento = DateOnly.FromDateTime(reloj.Ahora.AddYears(-azar.Next(1, 9)))
                });
        }
        db.Mascotas.AddRange(mascotas);
        await db.SaveChangesAsync();

        // ---- Citas: 5 meses de historial (para que los gráficos tengan datos) y unas pocas próximas ----
        var ahora = reloj.Ahora;
        var ocupadas = new List<Cita>(); // para no generar citas que se crucen entre sí
        var citas = new List<Cita>();

        bool Libre(Veterinario v, Mascota m, DateTime ini, DateTime fin) =>
            !ocupadas.Any(c => (c.VeterinarioId == v.Id || c.MascotaId == m.Id) && c.Inicio < fin && c.Fin > ini);

        void Agregar(DateTime dia, EstadoCita estado, bool pagada)
        {
            var servicio = servicios[azar.Next(servicios.Count)];
            var vet = veterinarios[azar.Next(veterinarios.Count)];
            var mascota = mascotas[azar.Next(mascotas.Count)];
            var inicio = dia.Date.AddHours(9).AddMinutes(30 * azar.Next(0, 16 - servicio.DuracionMinutos / 30));
            var fin = inicio.AddMinutes(servicio.DuracionMinutos);
            if (fin > dia.Date.AddHours(18) || !Libre(vet, mascota, inicio, fin)) return;

            var cita = new Cita
            {
                Mascota = mascota, Veterinario = vet, Servicio = servicio, Inicio = inicio, Fin = fin,
                Precio = servicio.Precio, Estado = estado, CreadaEn = inicio.AddDays(-2),
                Motivo = new[] { "Control de rutina", "Revisión por decaimiento", "Vacuna anual", "Picazón en la piel", "Chequeo preventivo" }[azar.Next(5)],
                Diagnostico = estado == EstadoCita.Atendida ? "Paciente en buen estado. Se indica seguimiento en 6 meses." : null
            };
            if (pagada)
                cita.Pagos.Add(new Pago
                {
                    Monto = cita.Precio, Estado = EstadoPago.Aprobado, Referencia = "SIM-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                    UltimosCuatro = "1111", Mensaje = "Pago aprobado.", Fecha = inicio.AddDays(-1)
                });
            citas.Add(cita);
            ocupadas.Add(cita);
        }

        // Historial: de lunes a sábado en los últimos ~150 días.
        for (var d = 150; d >= 3; d--)
        {
            var dia = ahora.Date.AddDays(-d);
            if (dia.DayOfWeek == DayOfWeek.Sunday) continue;
            for (var i = 0; i < azar.Next(1, 4); i++)
            {
                var cancelada = azar.NextDouble() < 0.1;
                Agregar(dia, cancelada ? EstadoCita.Cancelada : EstadoCita.Atendida, !cancelada && azar.NextDouble() < 0.85);
            }
        }

        // Citas de ayer/anteayer ya CONFIRMADAS y pagadas: el veterinario las "atiende" durante la demostración.
        var pasadas = 0;
        for (var d = 1; d <= 6 && pasadas < 4; d++)
        {
            var dia = ahora.Date.AddDays(-d);
            if (dia.DayOfWeek == DayOfWeek.Sunday) continue;
            var antes = citas.Count;
            Agregar(dia, EstadoCita.Confirmada, true);
            if (citas.Count > antes) pasadas++;
        }

        // Próximos 12 días: mezcla de pendientes (sin pago) y confirmadas (pagadas).
        for (var d = 1; d <= 12; d++)
        {
            var dia = ahora.Date.AddDays(d);
            if (dia.DayOfWeek == DayOfWeek.Sunday) continue;
            for (var i = 0; i < 2; i++)
            {
                var confirmada = azar.NextDouble() < 0.6;
                Agregar(dia, confirmada ? EstadoCita.Confirmada : EstadoCita.Pendiente, confirmada);
            }
        }

        db.Citas.AddRange(citas);
        await db.SaveChangesAsync();
    }
}
