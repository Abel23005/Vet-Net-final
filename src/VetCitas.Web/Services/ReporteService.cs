using System.Globalization;
using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Dtos;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Services;

public interface IReporteService
{
    Task<DashboardDto> DashboardAsync();
}

public class ReporteService(AppDbContext db, IReloj reloj) : IReporteService
{
    public async Task<DashboardDto> DashboardAsync()
    {
        var hoy = reloj.Ahora.Date;
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        var cultura = CultureInfo.CurrentCulture;

        var dto = new DashboardDto
        {
            CitasHoy = await db.Citas.CountAsync(c => c.Inicio >= hoy && c.Inicio < hoy.AddDays(1)
                                                      && c.Estado != EstadoCita.Cancelada),
            Mascotas = await db.Mascotas.CountAsync(m => m.Activo),
            Clientes = await (from ur in db.UserRoles
                              join r in db.Roles on ur.RoleId equals r.Id
                              where r.Name == Roles.Cliente
                              select ur.UserId).CountAsync(),
            IngresosMes = await db.Pagos.Where(p => p.Estado == EstadoPago.Aprobado && p.Fecha >= inicioMes)
                .SumAsync(p => (decimal?)p.Monto) ?? 0
        };

        // Citas agrupadas por estado: se incluyen los cuatro estados aunque alguno tenga 0.
        var porEstado = await db.Citas.GroupBy(c => c.Estado)
            .Select(g => new { Estado = g.Key, Total = g.Count() }).ToListAsync();
        var estados = Enum.GetValues<EstadoCita>();
        dto.CitasPorEstado = new Serie(
            estados.Select(e => e.ToString()).ToList(),
            estados.Select(e => (decimal)(porEstado.FirstOrDefault(x => x.Estado == e)?.Total ?? 0)).ToList());

        // Ingresos de los últimos 6 meses. Se agrupa en memoria porque son pocos registros
        // y así se evitan funciones de fecha específicas del motor de base de datos.
        var desde = inicioMes.AddMonths(-5);
        var pagos = await db.Pagos.Where(p => p.Estado == EstadoPago.Aprobado && p.Fecha >= desde)
            .Select(p => new { p.Fecha, p.Monto }).ToListAsync();
        var meses = Enumerable.Range(0, 6).Select(i => desde.AddMonths(i)).ToList();
        dto.IngresosPorMes = new Serie(
            meses.Select(m => cultura.TextInfo.ToTitleCase(m.ToString("MMM yyyy", cultura))).ToList(),
            meses.Select(m => pagos.Where(p => p.Fecha.Year == m.Year && p.Fecha.Month == m.Month).Sum(p => p.Monto)).ToList());

        // Los 5 servicios con más citas no canceladas.
        var topServicios = await db.Citas.Where(c => c.Estado != EstadoCita.Cancelada)
            .GroupBy(c => c.Servicio.Nombre)
            .Select(g => new { Nombre = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total).Take(5).ToListAsync();
        dto.ServiciosMasSolicitados = new Serie(
            topServicios.Select(x => x.Nombre).ToList(),
            topServicios.Select(x => (decimal)x.Total).ToList());

        return dto;
    }
}
