using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Services;

public interface IMascotaService
{
    Task<List<MascotaDto>> ListarAsync(UsuarioActual usuario);
    Task<List<MascotaDto>> ListarActivasAsync(UsuarioActual usuario);
    Task<MascotaFormDto?> ObtenerFormAsync(int id, UsuarioActual usuario);
    Task<Resultado> CrearAsync(MascotaFormDto dto, UsuarioActual usuario);
    Task<Resultado> EditarAsync(MascotaFormDto dto, UsuarioActual usuario);
    Task<Resultado> CambiarEstadoAsync(int id, UsuarioActual usuario);
    Task<HistorialMascotaDto?> HistorialAsync(int id, UsuarioActual usuario);
}

public class MascotaService(AppDbContext db, IMapper mapper, IReloj reloj) : IMascotaService
{
    /// <summary>Admin: todas las mascotas. Cliente: solo las suyas (nunca confía en un id enviado por el navegador).</summary>
    private IQueryable<Mascota> Propias(UsuarioActual u) =>
        u.EsAdmin ? db.Mascotas : db.Mascotas.Where(m => m.PropietarioId == u.Id);

    public Task<List<MascotaDto>> ListarAsync(UsuarioActual u) =>
        Propias(u).OrderByDescending(m => m.Activo).ThenBy(m => m.Nombre)
            .ProjectTo<MascotaDto>(mapper.ConfigurationProvider).ToListAsync();

    public Task<List<MascotaDto>> ListarActivasAsync(UsuarioActual u) =>
        Propias(u).Where(m => m.Activo).OrderBy(m => m.Nombre)
            .ProjectTo<MascotaDto>(mapper.ConfigurationProvider).ToListAsync();

    public async Task<MascotaFormDto?> ObtenerFormAsync(int id, UsuarioActual u)
    {
        var mascota = await Propias(u).AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
        return mascota is null ? null : mapper.Map<MascotaFormDto>(mascota);
    }

    public async Task<Resultado> CrearAsync(MascotaFormDto dto, UsuarioActual u)
    {
        // El cliente siempre es el propietario; solo el administrador puede registrar mascotas para otra persona.
        var propietarioId = u.EsAdmin ? dto.PropietarioId : u.Id;
        if (string.IsNullOrEmpty(propietarioId) || !await db.Users.AnyAsync(x => x.Id == propietarioId && x.Activo))
            return Resultado.Fallo("Selecciona un propietario válido.");

        var mascota = mapper.Map<Mascota>(dto);
        mascota.PropietarioId = propietarioId;
        db.Mascotas.Add(mascota);
        await db.SaveChangesAsync();
        return Resultado.Exito(mascota.Id);
    }

    public async Task<Resultado> EditarAsync(MascotaFormDto dto, UsuarioActual u)
    {
        var mascota = await Propias(u).FirstOrDefaultAsync(m => m.Id == dto.Id);
        if (mascota is null) return Resultado.Fallo("La mascota no existe.");

        // Map(origen, destino) copia solo los campos permitidos por el perfil: el propietario no cambia.
        mapper.Map(dto, mascota);
        await db.SaveChangesAsync();
        return Resultado.Exito(mascota.Id);
    }

    public async Task<Resultado> CambiarEstadoAsync(int id, UsuarioActual u)
    {
        var mascota = await Propias(u).FirstOrDefaultAsync(m => m.Id == id);
        if (mascota is null) return Resultado.Fallo("La mascota no existe.");

        // Borrado lógico: la mascota no se elimina porque su historial clínico debe conservarse.
        if (mascota.Activo)
        {
            var ahora = reloj.Ahora;
            var tieneCitasFuturas = await db.Citas.AnyAsync(c => c.MascotaId == id && c.Inicio > ahora
                && (c.Estado == EstadoCita.Pendiente || c.Estado == EstadoCita.Confirmada));
            if (tieneCitasFuturas)
                return Resultado.Fallo("No se puede desactivar: la mascota tiene citas próximas. Cancélalas primero.");
        }

        mascota.Activo = !mascota.Activo;
        await db.SaveChangesAsync();
        return Resultado.Exito(mascota.Id);
    }

    public async Task<HistorialMascotaDto?> HistorialAsync(int id, UsuarioActual u)
    {
        // El veterinario no es dueño, pero puede ver el historial de pacientes que ha tenido en su agenda.
        var consulta = u.EsVeterinario
            ? db.Mascotas.Where(m => m.Citas.Any(c => c.Veterinario.UsuarioId == u.Id))
            : Propias(u);

        var mascota = await consulta.ProjectTo<MascotaDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (mascota is null) return null;

        var atenciones = await db.Citas.Where(c => c.MascotaId == id && c.Estado == EstadoCita.Atendida)
            .OrderByDescending(c => c.Inicio)
            .ProjectTo<CitaDto>(mapper.ConfigurationProvider).ToListAsync();

        return new HistorialMascotaDto { Mascota = mascota, Atenciones = atenciones };
    }
}

public interface ICatalogoService
{
    Task<List<ServicioDto>> ServiciosActivosAsync();
    Task<List<VeterinarioDto>> VeterinariosActivosAsync();
    Task<List<UsuarioDto>> ClientesActivosAsync();
}

/// <summary>Listas de apoyo para los desplegables de los formularios.</summary>
public class CatalogoService(AppDbContext db, IMapper mapper) : ICatalogoService
{
    public Task<List<ServicioDto>> ServiciosActivosAsync() =>
        db.Servicios.Where(s => s.Activo).OrderBy(s => s.Nombre)
            .ProjectTo<ServicioDto>(mapper.ConfigurationProvider).ToListAsync();

    public Task<List<VeterinarioDto>> VeterinariosActivosAsync() =>
        db.Veterinarios.Where(v => v.Activo && v.Usuario.Activo).OrderBy(v => v.Usuario.NombreCompleto)
            .ProjectTo<VeterinarioDto>(mapper.ConfigurationProvider).ToListAsync();

    public Task<List<UsuarioDto>> ClientesActivosAsync() =>
        (from u in db.Users
         join ur in db.UserRoles on u.Id equals ur.UserId
         join r in db.Roles on ur.RoleId equals r.Id
         where r.Name == Roles.Cliente && u.Activo
         orderby u.NombreCompleto
         select u).ProjectTo<UsuarioDto>(mapper.ConfigurationProvider).ToListAsync();
}
