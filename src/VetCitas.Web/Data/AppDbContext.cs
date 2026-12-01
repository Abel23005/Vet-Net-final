using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<Usuario>(options)
{
    public DbSet<Mascota> Mascotas => Set<Mascota>();
    public DbSet<Veterinario> Veterinarios => Set<Veterinario>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<Cita> Citas => Set<Cita>();
    public DbSet<Pago> Pagos => Set<Pago>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Mascota>(e =>
        {
            e.Property(m => m.Especie).HasConversion<string>().HasMaxLength(20);
            e.HasOne(m => m.Propietario).WithMany(u => u.Mascotas)
                .HasForeignKey(m => m.PropietarioId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Veterinario>(e =>
        {
            e.HasIndex(v => v.Colegiatura).IsUnique();
            e.HasOne(v => v.Usuario).WithOne(u => u.PerfilVeterinario)
                .HasForeignKey<Veterinario>(v => v.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Servicio>(e =>
        {
            e.HasIndex(s => s.Nombre).IsUnique();
            e.Property(s => s.Precio).HasPrecision(10, 2);
        });

        builder.Entity<Cita>(e =>
        {
            e.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Precio).HasPrecision(10, 2);
            // Estos índices aceleran la validación de cruces de horario.
            e.HasIndex(c => new { c.VeterinarioId, c.Inicio });
            e.HasIndex(c => new { c.MascotaId, c.Inicio });
            e.HasOne(c => c.Mascota).WithMany(m => m.Citas)
                .HasForeignKey(c => c.MascotaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Veterinario).WithMany(v => v.Citas)
                .HasForeignKey(c => c.VeterinarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Servicio).WithMany(s => s.Citas)
                .HasForeignKey(c => c.ServicioId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Pago>(e =>
        {
            e.Property(p => p.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.Monto).HasPrecision(10, 2);
            // La base de datos garantiza como máximo UN pago aprobado por cita.
            e.HasIndex(p => p.CitaId).IsUnique().HasFilter("[Estado] = 'Aprobado'")
                .HasDatabaseName("IX_Pagos_CitaId_Aprobado");
            e.HasOne(p => p.Cita).WithMany(c => c.Pagos)
                .HasForeignKey(p => p.CitaId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
