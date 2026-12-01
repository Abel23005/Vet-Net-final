# 🐾 VetCitas — Sistema de reservas de citas para una clínica veterinaria

Proyecto final (semana 16). Aplicación web **ASP.NET Core MVC (.NET 10)** con **SQL Server**, autenticación con
**usuarios y roles**, **DataAnnotations**, **DTOs con AutoMapper**, **pasarela de pago simulada** y **gráficos** en el panel.

## Funcionalidades

| Rol | Qué puede hacer |
|---|---|
| **Cliente** | Registrarse, administrar sus mascotas, reservar citas eligiendo horarios libres, pagar en línea (simulado), cancelar y ver el historial clínico. |
| **Veterinario** | Ver su agenda, confirmar citas y registrar la atención (diagnóstico). |
| **Administrador** | Panel con gráficos, catálogo de servicios, veterinarios, usuarios y roles, todas las citas y mascotas. |

Reglas de negocio destacadas: no se permiten citas que se crucen para un mismo veterinario o mascota (con transacción
`SERIALIZABLE`), horario de 09:00 a 18:00 de lunes a sábado en bloques de 30 min, un solo pago aprobado por cita
(índice único filtrado), el cliente solo accede a sus propios datos.

## Estructura

```
src/VetCitas.Web/
  Controllers/   Reciben la petición HTTP y devuelven una vista (sin lógica de negocio)
  Services/      Reglas de negocio (CitaService, PagoService, MascotaService, ReporteService)
  Dtos/          Objetos de transferencia + DataAnnotations (validación)
  Mapping/       Perfil de AutoMapper (Entidad <-> DTO)
  Models/Entities/ Entidades de la base de datos
  Data/          DbContext, migraciones y datos iniciales (DbSeeder)
  Configuration/ Roles y opciones tipadas (appsettings / variables de entorno)
  Views/         Razor + Bootstrap 5
tests/VetCitas.Tests/  31 pruebas (reglas de negocio, pagos, mapeo y concurrencia contra SQL Server real)
```

## Ejecutar en local

Requisitos: .NET 10 SDK y SQL Server (o LocalDB).

```powershell
cd src/VetCitas.Web

# 1. Secretos locales (NO se suben a Git). Elige tú la contraseña del administrador y de los usuarios demo.
dotnet user-secrets set "Seed:AdminPassword" "TuClave123"
dotnet user-secrets set "Seed:DemoPassword"  "TuClave123"

# 2. La cadena de conexión de desarrollo está en appsettings.Development.json (SQL Server local, autenticación de Windows).
#    Al iniciar, la app aplica las migraciones y crea los datos de demostración.
dotnet run --launch-profile http
```

Abre <http://localhost:5205>. Usuarios de demostración (todos con la clave `Seed:DemoPassword`):
`admin@vetcitas.test`, `vet1@vetcitas.test`, `cliente1@vetcitas.test`.

Pruebas: `dotnet test` (la prueba de concurrencia usa SQL Server local y se omite sola si no existe).

## Variables de entorno (producción / nube)

Ningún secreto está en el código. En la nube se definen como variables de entorno (el doble guion bajo reemplaza a `:`).
Ver [`.env.example`](.env.example).

| Variable | Descripción |
|---|---|
| `ConnectionStrings__Default` | Cadena de conexión a SQL Server / Azure SQL (**obligatoria**) |
| `Seed__AdminPassword` | Contraseña del administrador inicial (si falta, no se crea) |
| `Seed__DatosDemo` / `Seed__DemoPassword` | Cargar datos de demostración y su contraseña |
| `AutoMapper__LicenseKey` | Licencia comunitaria de AutoMapper (opcional) |
| `Clinica__ZonaHoraria`, `Clinica__Cultura`, `Clinica__HoraApertura`, `Clinica__HoraCierre` | Parámetros de la clínica |
| `Database__MigrateOnStartup` | `false` para no aplicar migraciones al iniciar |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` detrás de un proxy/Docker |

## Pasarela de pago simulada

Tarjeta aprobada: `4111 1111 1111 1111` · Rechazada: `4000 0000 0000 0002` · Vencimiento futuro y CVV de 3 dígitos.
No se realiza ningún cobro real y jamás se guarda el número completo ni el CVV (solo los últimos 4 dígitos).
