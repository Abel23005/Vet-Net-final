using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using VetCitas.Web.Dtos;
using VetCitas.Web.Mapping;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

namespace VetCitas.Tests;

public class PagoYMapeoTests : IDisposable
{
    private readonly Entorno _e = new();

    public void Dispose() => _e.Dispose();

    private static TarjetaDto Tarjeta(int citaId, string numero = "4111 1111 1111 1111", string vence = "12/29") => new()
    {
        CitaId = citaId, Titular = "Carlos Mendoza", Numero = numero, Vencimiento = vence, Cvv = "123"
    };

    private async Task<int> NuevaCitaAsync(Web.Data.AppDbContext db)
    {
        var r = await _e.NuevoCitaService(db).CrearAsync(new CitaCrearDto
        {
            MascotaId = _e.MascotaId, VeterinarioId = _e.VeterinarioId, ServicioId = _e.ServicioId,
            Fecha = Entorno.Miercoles, Hora = "10:00", Motivo = "Control"
        }, _e.Cliente);
        return r.Id;
    }

    [Fact]
    public async Task Pago_aprobado_confirma_la_cita_y_guarda_solo_los_ultimos_4_digitos()
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);

        var r = await _e.NuevoPagoService(db).PagarAsync(Tarjeta(citaId), _e.Cliente);

        Assert.True(r.Ok, r.Error);
        var cita = await db.Citas.Include(c => c.Pagos).SingleAsync();
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
        var pago = Assert.Single(cita.Pagos);
        Assert.Equal(EstadoPago.Aprobado, pago.Estado);
        Assert.Equal("1111", pago.UltimosCuatro);
        Assert.DoesNotContain("4111", pago.Referencia + pago.Mensaje); // nunca se guarda el número completo
    }

    [Fact]
    public async Task Tarjeta_de_prueba_rechazada_registra_el_intento_y_deja_la_cita_pendiente()
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);

        var r = await _e.NuevoPagoService(db).PagarAsync(Tarjeta(citaId, "4000 0000 0000 0002"), _e.Cliente);

        Assert.False(r.Ok);
        Assert.Contains("fondos insuficientes", r.Error);
        var cita = await db.Citas.Include(c => c.Pagos).SingleAsync();
        Assert.Equal(EstadoCita.Pendiente, cita.Estado);
        Assert.Equal(EstadoPago.Rechazado, Assert.Single(cita.Pagos).Estado);
    }

    [Theory]
    [InlineData("4111 1111 1111 1112", "12/29", "no es válido")]   // falla Luhn
    [InlineData("4111 1111 1111 1111", "01/20", "vencida")]        // vencida
    public async Task Rechaza_tarjetas_invalidas_o_vencidas(string numero, string vence, string texto)
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);

        var r = await _e.NuevoPagoService(db).PagarAsync(Tarjeta(citaId, numero, vence), _e.Cliente);

        Assert.False(r.Ok);
        Assert.Contains(texto, r.Error);
    }

    [Fact]
    public async Task No_se_puede_pagar_dos_veces_la_misma_cita()
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);
        var pagos = _e.NuevoPagoService(db);

        Assert.True((await pagos.PagarAsync(Tarjeta(citaId), _e.Cliente)).Ok);
        var segundo = await pagos.PagarAsync(Tarjeta(citaId), _e.Cliente);

        Assert.False(segundo.Ok);
        Assert.Contains("ya fue pagada", segundo.Error);
    }

    [Fact]
    public async Task Un_cliente_no_puede_pagar_la_cita_de_otro()
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);

        var r = await _e.NuevoPagoService(db).PagarAsync(Tarjeta(citaId), _e.OtroCliente);

        Assert.False(r.Ok);
    }

    [Fact]
    public async Task Cancelar_una_cita_pagada_marca_el_pago_como_reembolsado()
    {
        await using var db = _e.NuevoContexto();
        var citaId = await NuevaCitaAsync(db);
        await _e.NuevoPagoService(db).PagarAsync(Tarjeta(citaId), _e.Cliente);

        Assert.True((await _e.NuevoCitaService(db).CancelarAsync(citaId, _e.Cliente)).Ok);

        Assert.Equal(EstadoPago.Reembolsado, (await db.Pagos.SingleAsync()).Estado);
    }

    [Fact]
    public void El_indice_unico_de_la_base_impide_dos_pagos_aprobados_aunque_el_codigo_falle()
    {
        using var db = _e.NuevoContexto();
        var cita = new Cita
        {
            MascotaId = _e.MascotaId, VeterinarioId = _e.VeterinarioId, ServicioId = _e.ServicioId,
            Inicio = new DateTime(2026, 12, 2, 10, 0, 0), Fin = new DateTime(2026, 12, 2, 10, 30, 0), Motivo = "x"
        };
        Pago Aprobado() => new() { Monto = 50, Estado = EstadoPago.Aprobado, Referencia = Guid.NewGuid().ToString("N"), UltimosCuatro = "1111" };
        cita.Pagos.Add(Aprobado());
        cita.Pagos.Add(Aprobado());
        db.Citas.Add(cita);

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Theory]
    [InlineData("4111111111111111", true)]
    [InlineData("4000000000000002", true)]
    [InlineData("4111111111111112", false)]
    [InlineData("123", false)]
    public void Algoritmo_de_Luhn(string numero, bool esperado) =>
        Assert.Equal(esperado, PasarelaPagoSimulada.PasaLuhn(numero));

    [Fact]
    public void La_configuracion_de_AutoMapper_es_valida()
    {
        // Falla si algún DTO tiene una propiedad que no se puede llenar: detecta errores de mapeo antes de ejecutar la app.
        var config = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance);
        config.AssertConfigurationIsValid();
    }
}
