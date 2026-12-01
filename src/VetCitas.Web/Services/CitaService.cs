using System.Data;
using System.Globalization;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Services;

public interface ICitaService
{
    Task<Paginado<CitaDto>> ListarAsync(UsuarioActual usuario, FiltroCitasDto filtro);
    Task<CitaDto?> ObtenerAsync(int id, UsuarioActual usuario);
    Task<List<string>> HorariosDisponiblesAsync(int veterinarioId, int servicioId, DateOnly fecha);
    Task<Resultado> CrearAsync(CitaCrearDto dto, UsuarioActual usuario);
    Task<Resultado> ConfirmarAsync(int id, UsuarioActual usuario);
    Task<Resultado> CancelarAsync(int id, UsuarioActual usuario);
    Task<Resultado> AtenderAsync(AtenderCitaDto dto, UsuarioActual usuario);
}

public class CitaService(AppDbContext db, IMapper mapper, IReloj reloj, IOptions<ClinicaOptions> opciones) : ICitaService
{
    private const int TamanoPagina = 10;
    private const int HorasMinimasParaCancelar = 2;
    private readonly ClinicaOptions _clinica = opciones.Value;

    /// <summary>
    /// Punto único de control de acceso a las citas:
    /// el administrador ve todo, el veterinario solo su agenda y el cliente solo las citas de sus mascotas.
    /// Todo método que lee o modifica una cita parte de esta consulta, así que un cliente nunca puede
    /// tocar la cita de otro aunque adivine el id en la URL.
    /// </summary>
    private IQueryable<Cita> Visibles(UsuarioActual u) =>
        u.EsAdmin ? db.Citas
        : u.EsVeterinario ? db.Citas.Where(c => c.Veterinario.UsuarioId == u.Id)
        : db.Citas.Where(c => c.Mascota.PropietarioId == u.Id);

    public async Task<Paginado<CitaDto>> ListarAsync(UsuarioActual u, FiltroCitasDto f)
    {
        var consulta = Visibles(u);

        if (f.Estado is { } estado)
            consulta = consulta.Where(c => c.Estado == estado);

        if (f.Fecha is { } fecha)
        {
            var desde = fecha.ToDateTime(TimeOnly.MinValue);
            var hasta = desde.AddDays(1);
            consulta = consulta.Where(c => c.Inicio >= desde && c.Inicio < hasta);
        }

        var total = await consulta.CountAsync();
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPagina));
        var pagina = Math.Clamp(f.Pagina, 1, paginas);

        // ProjectTo genera un SELECT solo con las columnas que necesita el DTO (no carga entidades completas).
        var elementos = await consulta
            .OrderByDescending(c => c.Inicio)
            .Skip((pagina - 1) * TamanoPagina)
            .Take(TamanoPagina)
            .ProjectTo<CitaDto>(mapper.ConfigurationProvider)
            .ToListAsync();

        return new Paginado<CitaDto>(elementos, pagina, paginas, total);
    }

    public Task<CitaDto?> ObtenerAsync(int id, UsuarioActual u) =>
        Visibles(u).Where(c => c.Id == id)
            .ProjectTo<CitaDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync();

    public async Task<List<string>> HorariosDisponiblesAsync(int veterinarioId, int servicioId, DateOnly fecha)
    {
        var servicio = await db.Servicios.AsNoTracking().FirstOrDefaultAsync(s => s.Id == servicioId && s.Activo);
        if (servicio is null || fecha.DayOfWeek == DayOfWeek.Sunday)
            return [];

        var dia = fecha.ToDateTime(TimeOnly.MinValue);
        var ocupadas = await db.Citas.AsNoTracking()
            .Where(c => c.VeterinarioId == veterinarioId && c.Estado != EstadoCita.Cancelada
                        && c.Inicio >= dia && c.Inicio < dia.AddDays(1))
            .Select(c => new { c.Inicio, c.Fin })
            .ToListAsync();

        var ahora = reloj.Ahora;
        var cierre = dia.AddHours(_clinica.HoraCierre);
        var horarios = new List<string>();

        // Se recorre la jornada en bloques fijos y se descarta lo que ya pasó o se cruza con otra cita.
        for (var inicio = dia.AddHours(_clinica.HoraApertura);
             inicio.AddMinutes(servicio.DuracionMinutos) <= cierre;
             inicio = inicio.AddMinutes(_clinica.IntervaloMinutos))
        {
            var fin = inicio.AddMinutes(servicio.DuracionMinutos);
            if (inicio <= ahora) continue;
            if (ocupadas.Any(o => o.Inicio < fin && o.Fin > inicio)) continue;
            horarios.Add(inicio.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        return horarios;
    }

    public async Task<Resultado> CrearAsync(CitaCrearDto dto, UsuarioActual u)
    {
        if (dto.MascotaId is null || dto.ServicioId is null || dto.VeterinarioId is null || dto.Fecha is null ||
            !TimeOnly.TryParseExact(dto.Hora, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora))
        {
            return Resultado.Fallo("Los datos de la reserva no son válidos.");
        }

        var inicio = dto.Fecha.Value.ToDateTime(hora);

        // La base de datos en la nube (Azure SQL) puede fallar de forma transitoria. La estrategia de ejecución
        // repite TODO el bloque si eso ocurre; por eso el bloque empieza limpiando el ChangeTracker.
        var estrategia = db.Database.CreateExecutionStrategy();
        return await estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();

            // Si la mascota no es del usuario se responde igual que si no existiera (no se revela información).
            var mascota = await db.Mascotas.AsNoTracking().FirstOrDefaultAsync(m =>
                m.Id == dto.MascotaId && m.Activo && (u.EsAdmin || m.PropietarioId == u.Id));
            if (mascota is null) return Resultado.Fallo("La mascota seleccionada no existe.");

            var servicio = await db.Servicios.AsNoTracking().FirstOrDefaultAsync(s => s.Id == dto.ServicioId && s.Activo);
            if (servicio is null) return Resultado.Fallo("El servicio seleccionado no está disponible.");

            var veterinarioActivo = await db.Veterinarios.AnyAsync(v => v.Id == dto.VeterinarioId && v.Activo);
            if (!veterinarioActivo) return Resultado.Fallo("El veterinario seleccionado no está disponible.");

            var fin = inicio.AddMinutes(servicio.DuracionMinutos);
            var errorHorario = ValidarHorario(inicio, fin);
            if (errorHorario is not null) return Resultado.Fallo(errorHorario);

            // Aislamiento SERIALIZABLE: entre "verificar que no hay cruce" e "insertar" nadie puede colarse otra cita
            // en ese rango. Sin esto, dos clientes que reservan el mismo horario a la vez pasarían ambos la validación.
            await using var transaccion = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            // Dos citas se cruzan si cada una empieza antes de que termine la otra.
            var veterinarioOcupado = await db.Citas.AnyAsync(c => c.VeterinarioId == dto.VeterinarioId
                && c.Estado != EstadoCita.Cancelada && c.Inicio < fin && c.Fin > inicio);
            if (veterinarioOcupado) return Resultado.Fallo("El veterinario ya tiene una cita en ese horario. Elige otro.");

            var mascotaOcupada = await db.Citas.AnyAsync(c => c.MascotaId == dto.MascotaId
                && c.Estado != EstadoCita.Cancelada && c.Inicio < fin && c.Fin > inicio);
            if (mascotaOcupada) return Resultado.Fallo("La mascota ya tiene una cita en ese horario.");

            var cita = new Cita
            {
                MascotaId = mascota.Id,
                VeterinarioId = dto.VeterinarioId.Value,
                ServicioId = servicio.Id,
                Inicio = inicio,
                Fin = fin,
                Precio = servicio.Precio, // se congela la tarifa del momento
                Motivo = dto.Motivo.Trim(),
                Estado = EstadoCita.Pendiente,
                CreadaEn = reloj.Ahora
            };
            db.Citas.Add(cita);
            await db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return Resultado.Exito(cita.Id);
        });
    }

    /// <summary>Reglas de agenda de la clínica. Devuelve el motivo del rechazo o null si el horario es válido.</summary>
    private string? ValidarHorario(DateTime inicio, DateTime fin)
    {
        if (inicio <= reloj.Ahora) return "La cita debe ser en una fecha y hora futura.";
        if (inicio.DayOfWeek == DayOfWeek.Sunday) return "La clínica no atiende los domingos.";

        var apertura = inicio.Date.AddHours(_clinica.HoraApertura);
        var cierre = inicio.Date.AddHours(_clinica.HoraCierre);
        if (inicio < apertura || fin > cierre)
            return $"El horario de atención es de {_clinica.HoraApertura:00}:00 a {_clinica.HoraCierre:00}:00.";

        // Las citas solo pueden comenzar en bloques exactos (por ejemplo cada 30 minutos desde la apertura).
        if ((inicio - apertura).TotalMinutes % _clinica.IntervaloMinutos != 0)
            return "El horario seleccionado no es válido.";

        return null;
    }

    public async Task<Resultado> ConfirmarAsync(int id, UsuarioActual u)
    {
        // Los clientes no confirman: su cita se confirma sola cuando pagan (ver PagoService).
        if (u.EsCliente) return Resultado.Fallo("No tienes permiso para confirmar citas.");

        var cita = await Visibles(u).FirstOrDefaultAsync(c => c.Id == id);
        if (cita is null) return Resultado.Fallo("La cita no existe.");
        if (cita.Estado != EstadoCita.Pendiente) return Resultado.Fallo("Solo se pueden confirmar citas pendientes.");

        cita.Estado = EstadoCita.Confirmada;
        await db.SaveChangesAsync();
        return Resultado.Exito(cita.Id);
    }

    public async Task<Resultado> CancelarAsync(int id, UsuarioActual u)
    {
        var cita = await Visibles(u).Include(c => c.Pagos).FirstOrDefaultAsync(c => c.Id == id);
        if (cita is null) return Resultado.Fallo("La cita no existe.");
        if (cita.Estado is not (EstadoCita.Pendiente or EstadoCita.Confirmada))
            return Resultado.Fallo("Esta cita ya no se puede cancelar.");

        // El cliente no puede cancelar a último momento; el personal de la clínica sí.
        if (u.EsCliente && cita.Inicio - reloj.Ahora < TimeSpan.FromHours(HorasMinimasParaCancelar))
            return Resultado.Fallo($"Solo puedes cancelar hasta {HorasMinimasParaCancelar} horas antes de la cita.");

        cita.Estado = EstadoCita.Cancelada;

        // Si ya estaba pagada, el pago pasa a "Reembolsado" (en un sistema real aquí se llamaría a la pasarela).
        foreach (var pago in cita.Pagos.Where(p => p.Estado == EstadoPago.Aprobado))
            pago.Estado = EstadoPago.Reembolsado;

        await db.SaveChangesAsync();
        return Resultado.Exito(cita.Id);
    }

    public async Task<Resultado> AtenderAsync(AtenderCitaDto dto, UsuarioActual u)
    {
        if (u.EsCliente) return Resultado.Fallo("No tienes permiso para atender citas.");

        var cita = await Visibles(u).FirstOrDefaultAsync(c => c.Id == dto.Id);
        if (cita is null) return Resultado.Fallo("La cita no existe.");
        if (cita.Estado != EstadoCita.Confirmada) return Resultado.Fallo("Solo se pueden atender citas confirmadas.");
        if (cita.Inicio > reloj.Ahora) return Resultado.Fallo("Aún no es la hora de esta cita.");

        cita.Diagnostico = dto.Diagnostico.Trim();
        cita.Estado = EstadoCita.Atendida;
        await db.SaveChangesAsync();
        return Resultado.Exito(cita.Id);
    }
}
