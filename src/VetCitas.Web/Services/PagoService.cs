using System.Globalization;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Services;

public record ResultadoPasarela(bool Aprobado, string Mensaje, string Referencia);

/// <summary>
/// Contrato de la pasarela de pagos. Hoy hay una implementación simulada; para usar una real
/// (Culqi, Stripe, Niubiz...) solo se cambia la clase registrada en Program.cs, sin tocar PagoService.
/// </summary>
public interface IPasarelaPago
{
    ResultadoPasarela Procesar(TarjetaDto tarjeta, decimal monto);
}

/// <summary>
/// Pasarela SIMULADA para la demostración. Reglas:
///  - Valida el número con el algoritmo de Luhn y que la tarjeta no esté vencida.
///  - 4000 0000 0000 0002 siempre es rechazada (fondos insuficientes); cualquier otra tarjeta válida se aprueba.
/// </summary>
public class PasarelaPagoSimulada(IReloj reloj) : IPasarelaPago
{
    public const string TarjetaRechazada = "4000000000000002";

    public ResultadoPasarela Procesar(TarjetaDto tarjeta, decimal monto)
    {
        var referencia = "SIM-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var numero = SoloDigitos(tarjeta.Numero);

        if (!PasaLuhn(numero))
            return new(false, "El número de tarjeta no es válido.", referencia);

        // Vencimiento "MM/AA": la tarjeta vale hasta el último día de ese mes.
        var partes = tarjeta.Vencimiento.Split('/');
        var vence = new DateTime(2000 + int.Parse(partes[1], CultureInfo.InvariantCulture),
            int.Parse(partes[0], CultureInfo.InvariantCulture), 1).AddMonths(1);
        if (vence <= reloj.Ahora)
            return new(false, "La tarjeta está vencida.", referencia);

        if (numero == TarjetaRechazada)
            return new(false, "Pago rechazado: fondos insuficientes.", referencia);

        return new(true, "Pago aprobado.", referencia);
    }

    public static string SoloDigitos(string texto) => new(texto.Where(char.IsDigit).ToArray());

    /// <summary>Algoritmo de Luhn: detecta errores de digitación en el número de tarjeta.</summary>
    public static bool PasaLuhn(string numero)
    {
        if (numero.Length < 13) return false;
        var suma = 0;
        var duplicar = false;
        for (var i = numero.Length - 1; i >= 0; i--)
        {
            var digito = numero[i] - '0';
            if (duplicar)
            {
                digito *= 2;
                if (digito > 9) digito -= 9;
            }
            suma += digito;
            duplicar = !duplicar;
        }
        return suma % 10 == 0;
    }
}

public interface IPagoService
{
    Task<Resultado> PagarAsync(TarjetaDto tarjeta, UsuarioActual usuario);
    Task<List<PagoDto>> ListarDeCitaAsync(int citaId, UsuarioActual usuario);
}

public class PagoService(AppDbContext db, IMapper mapper, IPasarelaPago pasarela, IReloj reloj) : IPagoService
{
    public async Task<Resultado> PagarAsync(TarjetaDto t, UsuarioActual u)
    {
        // Solo el dueño de la mascota (o un administrador) puede pagar la cita.
        var cita = await db.Citas.Include(c => c.Pagos)
            .FirstOrDefaultAsync(c => c.Id == t.CitaId && (u.EsAdmin || c.Mascota.PropietarioId == u.Id));
        if (cita is null) return Resultado.Fallo("La cita no existe.");
        if (cita.Estado == EstadoCita.Cancelada) return Resultado.Fallo("No se puede pagar una cita cancelada.");
        if (cita.Pagos.Any(p => p.Estado == EstadoPago.Aprobado)) return Resultado.Fallo("Esta cita ya fue pagada.");

        var respuesta = pasarela.Procesar(t, cita.Precio);
        var numero = PasarelaPagoSimulada.SoloDigitos(t.Numero);

        // Se registra el intento (aprobado o no) pero NUNCA el número completo ni el CVV: solo los últimos 4 dígitos.
        cita.Pagos.Add(new Pago
        {
            Monto = cita.Precio,
            Estado = respuesta.Aprobado ? EstadoPago.Aprobado : EstadoPago.Rechazado,
            Referencia = respuesta.Referencia,
            UltimosCuatro = numero[^4..],
            Mensaje = respuesta.Mensaje,
            Fecha = reloj.Ahora
        });

        // Pagar equivale a confirmar la reserva.
        if (respuesta.Aprobado && cita.Estado == EstadoCita.Pendiente)
            cita.Estado = EstadoCita.Confirmada;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Doble clic o dos pestañas: el índice único filtrado de la base de datos impide un segundo pago aprobado.
            return Resultado.Fallo("Esta cita ya fue pagada.");
        }

        return respuesta.Aprobado ? Resultado.Exito(cita.Id) : Resultado.Fallo(respuesta.Mensaje);
    }

    public Task<List<PagoDto>> ListarDeCitaAsync(int citaId, UsuarioActual u) =>
        db.Pagos.Where(p => p.CitaId == citaId && (u.EsAdmin || p.Cita.Mascota.PropietarioId == u.Id))
            .OrderByDescending(p => p.Fecha)
            .ProjectTo<PagoDto>(mapper.ConfigurationProvider).ToListAsync();
}
