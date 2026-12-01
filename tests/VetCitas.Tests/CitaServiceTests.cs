using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Tests;

/// <summary>Reglas de negocio de las citas: horarios, cruces, permisos y estados.</summary>
public class CitaServiceTests : IDisposable
{
    private readonly Entorno _e = new();

    public void Dispose() => _e.Dispose();

    private CitaCrearDto Reserva(string hora, DateOnly? fecha = null, int? servicio = null, int? mascota = null) => new()
    {
        MascotaId = mascota ?? _e.MascotaId,
        VeterinarioId = _e.VeterinarioId,
        ServicioId = servicio ?? _e.ServicioId,
        Fecha = fecha ?? Entorno.Miercoles,
        Hora = hora,
        Motivo = "Control de rutina"
    };

    [Fact]
    public async Task Crear_con_datos_validos_guarda_la_cita_pendiente_con_el_precio_del_servicio()
    {
        await using var db = _e.NuevoContexto();
        var r = await _e.NuevoCitaService(db).CrearAsync(Reserva("10:00"), _e.Cliente);

        Assert.True(r.Ok, r.Error);
        var cita = await db.Citas.SingleAsync();
        Assert.Equal(EstadoCita.Pendiente, cita.Estado);
        Assert.Equal(50m, cita.Precio);
        Assert.Equal(new DateTime(2026, 12, 2, 10, 30, 0), cita.Fin); // 10:00 + 30 min
    }

    [Fact]
    public async Task No_permite_dos_citas_con_el_mismo_veterinario_a_la_misma_hora()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        Assert.True((await servicio.CrearAsync(Reserva("10:00"), _e.Cliente)).Ok);

        var segunda = await servicio.CrearAsync(Reserva("10:00", mascota: _e.Mascota2Id), _e.Cliente);

        Assert.False(segunda.Ok);
        Assert.Contains("ya tiene una cita", segunda.Error);
    }

    [Fact]
    public async Task Detecta_cruce_parcial_entre_una_cita_larga_y_otra_que_empieza_dentro_de_ella()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        // Baño: 10:00 a 11:00
        Assert.True((await servicio.CrearAsync(Reserva("10:00", servicio: _e.ServicioLargoId), _e.Cliente)).Ok);

        var cruce = await servicio.CrearAsync(Reserva("10:30", mascota: _e.Mascota2Id), _e.Cliente);

        Assert.False(cruce.Ok);
    }

    [Fact]
    public async Task Permite_citas_consecutivas_que_se_tocan_sin_solaparse()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        Assert.True((await servicio.CrearAsync(Reserva("10:00"), _e.Cliente)).Ok);          // 10:00-10:30

        var siguiente = await servicio.CrearAsync(Reserva("10:30", mascota: _e.Mascota2Id), _e.Cliente); // 10:30-11:00

        Assert.True(siguiente.Ok, siguiente.Error);
    }

    [Fact]
    public async Task Una_cita_cancelada_libera_el_horario()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        var primera = await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);
        Assert.True((await servicio.CancelarAsync(primera.Id, _e.Cliente)).Ok);

        var otra = await servicio.CrearAsync(Reserva("10:00", mascota: _e.Mascota2Id), _e.Cliente);

        Assert.True(otra.Ok, otra.Error);
    }

    [Theory]
    [InlineData("08:30", "horario de atención")]  // antes de abrir
    [InlineData("18:00", "horario de atención")]  // después de cerrar
    [InlineData("10:10", "no es válido")]         // no está en un bloque de 30 min
    public async Task Rechaza_horarios_fuera_de_la_jornada_o_fuera_de_los_bloques(string hora, string textoEsperado)
    {
        await using var db = _e.NuevoContexto();
        var r = await _e.NuevoCitaService(db).CrearAsync(Reserva(hora), _e.Cliente);

        Assert.False(r.Ok);
        Assert.Contains(textoEsperado, r.Error);
    }

    [Fact]
    public async Task Rechaza_un_servicio_que_termina_despues_del_cierre()
    {
        await using var db = _e.NuevoContexto();
        // Baño dura 60 min: empezar 17:30 terminaría 18:30, la clínica cierra a las 18:00.
        var r = await _e.NuevoCitaService(db).CrearAsync(Reserva("17:30", servicio: _e.ServicioLargoId), _e.Cliente);

        Assert.False(r.Ok);
    }

    [Fact]
    public async Task Rechaza_domingos_y_fechas_pasadas()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);

        var domingo = await servicio.CrearAsync(Reserva("10:00", new DateOnly(2026, 12, 6)), _e.Cliente);
        var ayer = await servicio.CrearAsync(Reserva("10:00", new DateOnly(2026, 11, 30)), _e.Cliente);

        Assert.False(domingo.Ok);
        Assert.Contains("domingos", domingo.Error);
        Assert.False(ayer.Ok);
        Assert.Contains("futura", ayer.Error);
    }

    [Fact]
    public async Task Un_cliente_no_puede_reservar_para_la_mascota_de_otro()
    {
        await using var db = _e.NuevoContexto();
        var r = await _e.NuevoCitaService(db).CrearAsync(Reserva("10:00"), _e.OtroCliente);

        Assert.False(r.Ok);
        Assert.Empty(db.Citas);
    }

    [Fact]
    public async Task Un_cliente_no_puede_ver_ni_cancelar_la_cita_de_otro_cliente()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        var cita = await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);

        Assert.Null(await servicio.ObtenerAsync(cita.Id, _e.OtroCliente));
        Assert.False((await servicio.CancelarAsync(cita.Id, _e.OtroCliente)).Ok);
        Assert.NotNull(await servicio.ObtenerAsync(cita.Id, _e.Cliente));
        Assert.NotNull(await servicio.ObtenerAsync(cita.Id, _e.Vet));   // el veterinario ve su agenda
        Assert.NotNull(await servicio.ObtenerAsync(cita.Id, _e.Admin)); // el admin ve todo
    }

    [Fact]
    public async Task El_listado_de_un_cliente_solo_incluye_sus_citas()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);

        Assert.Equal(1, (await servicio.ListarAsync(_e.Cliente, new FiltroCitasDto())).Total);
        Assert.Equal(0, (await servicio.ListarAsync(_e.OtroCliente, new FiltroCitasDto())).Total);
    }

    [Fact]
    public async Task El_cliente_no_puede_cancelar_con_menos_de_2_horas_pero_el_admin_si()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        // Reloj en martes 10:00 -> cita hoy 11:00 queda a 1 hora.
        var cita = await servicio.CrearAsync(Reserva("11:00", new DateOnly(2026, 12, 1)), _e.Cliente);
        Assert.True(cita.Ok, cita.Error);

        Assert.False((await servicio.CancelarAsync(cita.Id, _e.Cliente)).Ok);
        Assert.True((await servicio.CancelarAsync(cita.Id, _e.Admin)).Ok);
    }

    [Fact]
    public async Task Atender_exige_cita_confirmada_y_que_ya_haya_llegado_la_hora()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        var cita = await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);
        var dto = new AtenderCitaDto { Id = cita.Id, Diagnostico = "Paciente sano, control en 6 meses" };

        Assert.False((await servicio.AtenderAsync(dto, _e.Vet)).Ok);          // sigue pendiente
        Assert.True((await servicio.ConfirmarAsync(cita.Id, _e.Vet)).Ok);
        Assert.False((await servicio.AtenderAsync(dto, _e.Vet)).Ok);          // confirmada pero es futura

        _e.Tiempo.Ahora = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero); // ya pasó la hora (11:00 Lima)
        Assert.True((await servicio.AtenderAsync(dto, _e.Vet)).Ok);
        Assert.Equal(EstadoCita.Atendida, (await db.Citas.SingleAsync()).Estado);
    }

    [Fact]
    public async Task Un_cliente_no_puede_confirmar_ni_atender()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        var cita = await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);

        Assert.False((await servicio.ConfirmarAsync(cita.Id, _e.Cliente)).Ok);
        Assert.False((await servicio.AtenderAsync(new AtenderCitaDto { Id = cita.Id, Diagnostico = "Intento de cliente" }, _e.Cliente)).Ok);
    }

    [Fact]
    public async Task Los_horarios_disponibles_excluyen_los_ocupados_y_los_domingos()
    {
        await using var db = _e.NuevoContexto();
        var servicio = _e.NuevoCitaService(db);
        await servicio.CrearAsync(Reserva("10:00"), _e.Cliente);

        var horarios = await servicio.HorariosDisponiblesAsync(_e.VeterinarioId, _e.ServicioId, Entorno.Miercoles);

        Assert.DoesNotContain("10:00", horarios);
        Assert.Contains("09:00", horarios);
        Assert.Contains("10:30", horarios);
        Assert.Contains("17:30", horarios);       // última hora de 30 min
        Assert.DoesNotContain("18:00", horarios);
        Assert.Empty(await servicio.HorariosDisponiblesAsync(_e.VeterinarioId, _e.ServicioId, new DateOnly(2026, 12, 6)));
    }
}
