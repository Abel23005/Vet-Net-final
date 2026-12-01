using AutoMapper;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Mapping;

/// <summary>Reglas Entidad ⇄ DTO. Las vistas nunca reciben ni envían entidades de la base de datos.</summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Lectura (Entidad -> DTO). Por convención "PropietarioNombre" = Propietario.Nombre... se declara explícito.
        CreateMap<Mascota, MascotaDto>()
            .ForMember(d => d.PropietarioNombre, o => o.MapFrom(s => s.Propietario.NombreCompleto));

        CreateMap<Servicio, ServicioDto>();

        // Aplanamiento (flattening): UsuarioNombreCompleto <- Usuario.NombreCompleto
        CreateMap<Veterinario, VeterinarioDto>();

        // MascotaNombre <- Mascota.Nombre, VeterinarioUsuarioNombreCompleto <- Veterinario.Usuario.NombreCompleto, ...
        CreateMap<Cita, CitaDto>()
            .ForMember(d => d.Pagada, o => o.MapFrom(s => s.Pagos.Any(p => p.Estado == EstadoPago.Aprobado)));

        CreateMap<Pago, PagoDto>();

        CreateMap<Usuario, UsuarioDto>()
            .ForMember(d => d.Telefono, o => o.MapFrom(s => s.PhoneNumber))
            .ForMember(d => d.Rol, o => o.Ignore());

        // Escritura (DTO -> Entidad). Se ignora todo lo que el usuario no debe poder modificar (anti over-posting).
        CreateMap<MascotaFormDto, Mascota>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Especie, o => o.MapFrom(s => s.Especie!.Value))
            .ForMember(d => d.Activo, o => o.Ignore())
            .ForMember(d => d.PropietarioId, o => o.Ignore())
            .ForMember(d => d.Propietario, o => o.Ignore())
            .ForMember(d => d.Citas, o => o.Ignore());
        CreateMap<Mascota, MascotaFormDto>();

        CreateMap<ServicioFormDto, Servicio>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Activo, o => o.Ignore())
            .ForMember(d => d.Citas, o => o.Ignore());
        CreateMap<Servicio, ServicioFormDto>();

        CreateMap<VeterinarioEditarDto, Veterinario>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.UsuarioId, o => o.Ignore())
            .ForMember(d => d.Usuario, o => o.Ignore())
            .ForMember(d => d.Activo, o => o.Ignore())
            .ForMember(d => d.Citas, o => o.Ignore());
        CreateMap<Veterinario, VeterinarioEditarDto>()
            .ForMember(d => d.NombreCompleto, o => o.MapFrom(s => s.Usuario.NombreCompleto));
    }
}
