# Diseño técnico — VetCitas

## 1. Modelo Entidad-Relación

```mermaid
erDiagram
    USUARIO ||--o{ MASCOTA : "es propietario de"
    USUARIO ||--o| VETERINARIO : "tiene perfil profesional"
    USUARIO }o--o{ ROL : "UserRoles (Identity)"
    MASCOTA ||--o{ CITA : "recibe"
    VETERINARIO ||--o{ CITA : "atiende"
    SERVICIO ||--o{ CITA : "se presta en"
    CITA ||--o{ PAGO : "se paga con"

    USUARIO {
        string Id PK
        string Email "único"
        string PasswordHash "hash, nunca la clave"
        string NombreCompleto
        string PhoneNumber
        bool Activo
    }
    ROL {
        string Id PK
        string Name "Administrador | Veterinario | Cliente"
    }
    MASCOTA {
        int Id PK
        string Nombre
        string Especie
        string Raza
        date FechaNacimiento
        bool Activo "borrado lógico"
        string PropietarioId FK
    }
    VETERINARIO {
        int Id PK
        string UsuarioId FK "1 a 1"
        string Especialidad
        string Colegiatura "única"
        bool Activo
    }
    SERVICIO {
        int Id PK
        string Nombre "único"
        string Descripcion
        int DuracionMinutos
        decimal Precio
        bool Activo
    }
    CITA {
        int Id PK
        int MascotaId FK
        int VeterinarioId FK
        int ServicioId FK
        datetime Inicio
        datetime Fin
        string Estado "Pendiente | Confirmada | Atendida | Cancelada"
        decimal Precio "copia del precio al reservar"
        string Motivo
        string Diagnostico
    }
    PAGO {
        int Id PK
        int CitaId FK
        decimal Monto
        string Estado "Aprobado | Rechazado | Reembolsado"
        string Referencia
        string UltimosCuatro "solo 4 dígitos"
        datetime Fecha
    }
```

**Decisiones de diseño del modelo**

- **Borrado lógico** (`Activo`) en mascotas, servicios y veterinarios: no se eliminan porque las citas antiguas y el historial clínico deben conservarse (por eso todas las claves foráneas usan `DeleteBehavior.Restrict`).
- `Cita.Precio` guarda **una copia** del precio del servicio al reservar: si luego cambia la tarifa, las citas ya creadas no se alteran.
- Índices: `(VeterinarioId, Inicio)` y `(MascotaId, Inicio)` aceleran la validación de cruces de horario; `Colegiatura` y `Servicio.Nombre` son únicos.
- **Índice único filtrado** `IX_Pagos_CitaId_Aprobado` (`WHERE Estado = 'Aprobado'`): la propia base de datos garantiza **un solo pago aprobado por cita**, aunque dos peticiones lleguen a la vez.
- Los enumerados se guardan como texto (legible al consultar la base de datos).

## 2. Diagrama de arquitectura

```mermaid
flowchart LR
    N["Navegador<br/>(HTML + Bootstrap + JS)"] -- "HTTPS" --> A

    subgraph A["Azure App Service (Linux) — ASP.NET Core MVC · .NET 10"]
        direction TB
        M["Pipeline / Middleware<br/>HTTPS · Cabeceras de seguridad · Cultura<br/>Autenticación (cookie) · Autorización"]
        C["Controllers<br/>reciben la petición y eligen la vista"]
        S["Services<br/>reglas de negocio:<br/>cruces de horario, pagos, permisos"]
        D["AutoMapper + DTOs<br/>(DataAnnotations)"]
        E["Entity Framework Core"]
        V["Vistas Razor"]
        M --> C --> S --> E
        S --> D --> V
        C --> D
    end

    A -- "TCP 1433 · TLS<br/>cadena de conexión en variable de entorno" --> B[("Azure SQL Database<br/>SQL Server")]
    N -. "carga Chart.js (CDN)" .-> CDN["cdn.jsdelivr.net"]
    N -- "fetch /Citas/Horarios (JSON)" --> A
```

### Flujo cliente-servidor de una reserva (para explicar en vivo)

1. El **navegador** pide `GET /Citas/Crear`. El *middleware* revisa la cookie de sesión; el atributo `[Authorize(Roles = "Administrador,Cliente")]` decide si pasa.
2. El **controller** carga listas (mascotas del usuario, servicios, veterinarios) y devuelve la **vista Razor**.
3. Al elegir veterinario, servicio y fecha, el JavaScript hace `fetch` a `/Citas/Horarios` (JSON) y llena el desplegable con las horas libres — sin recargar la página.
4. El formulario envía `POST /Citas/Crear` con el **token antifalsificación** (CSRF). *Model binding* convierte el formulario en `CitaCrearDto` y **DataAnnotations** validan los datos (en el navegador con jQuery Validation y otra vez en el servidor).
5. `CitaService.CrearAsync` aplica las reglas: la mascota es del usuario, horario de atención, bloques de 30 min, **sin cruces** dentro de una transacción `SERIALIZABLE`.
6. **EF Core** genera el `INSERT` hacia SQL Server. El controller redirige (patrón *Post/Redirect/Get*) a `/Citas/Detalle/{id}`, donde **AutoMapper** (`ProjectTo`) convierte entidad → `CitaDto` para la vista.

## 3. Justificación tecnológica

### ¿Por qué MVC y no API + Frontend separado?

| Criterio | MVC (elegido) | API + SPA |
|---|---|---|
| Despliegues | **1** (una sola aplicación) | 2 (API y frontend) |
| Autenticación | Cookie de Identity, **HttpOnly** y protegida contra CSRF | JWT en el navegador: hay que guardarlo y protegerlo |
| CORS | No existe el problema | Hay que configurarlo |
| Tiempo de entrega | Menor: servidor y vistas comparten tipos | Mayor: duplicar modelos y validaciones |
| Validación | Los mismos DataAnnotations validan en cliente y servidor | Se duplican en JS |
| Cuándo conviene lo otro | — | App móvil, varios clientes o equipos de frontend separados |

El producto es una aplicación web con formularios, roles y paneles, sin app móvil: **MVC** da el menor riesgo y menos piezas
que desplegar y explicar. Las partes dinámicas (horarios libres, gráficos) usan JavaScript puntual (`fetch` + Chart.js).

### Otras decisiones

- **.NET 10 + Entity Framework Core + SQL Server / Azure SQL**: lo exigido por el curso, con migraciones versionadas en el repositorio.
- **ASP.NET Core Identity**: hashing de contraseñas (PBKDF2), bloqueo por intentos fallidos, roles y cookies listos y auditados; no se reinventa la seguridad.
- **Capa de servicios**: los controllers quedan delgados y la lógica de negocio se prueba sin HTTP (31 pruebas automatizadas).
- **DTOs + AutoMapper**: las vistas nunca reciben ni envían entidades de la base de datos → evita el *over-posting* (que alguien envíe campos como `Rol` o `PropietarioId` editando la petición) y desacopla la base de la interfaz.
- **Azure App Service + Azure SQL (planes gratuitos)**: la nube que ya conoce el equipo, con HTTPS y variables de entorno gestionadas.
- **Pasarela de pago simulada detrás de una interfaz (`IPasarelaPago`)**: para usar una real basta cambiar la clase registrada en `Program.cs`.

## 4. Seguridad aplicada (resumen para la exposición)

| Amenaza | Medida | Dónde está |
|---|---|---|
| Acceso sin sesión | Política por defecto: **todo requiere autenticación** salvo `[AllowAnonymous]` | `Program.cs` |
| Acceso a datos de otros usuarios | Cada servicio filtra por dueño/rol (`Visibles`, `Propias`) | `CitaService`, `MascotaService` |
| Escalada de privilegios al registrarse | El rol lo asigna el servidor, nunca el formulario | `CuentaController.Registrarse` |
| Over-posting | DTOs + perfil de AutoMapper con `Ignore()` | `MappingProfile` |
| CSRF | `AutoValidateAntiforgeryToken` global (los POST sin token reciben 400) | `Program.cs` |
| Fuerza bruta | Bloqueo de 5 min tras 5 intentos; mensaje genérico de error | `Program.cs`, `CuentaController` |
| XSS / clickjacking | Razor codifica la salida; CSP, `X-Frame-Options: DENY`, `nosniff` | middleware en `Program.cs` |
| Robo de cookie | `HttpOnly`, `Secure` en producción, `SameSite=Lax` | `Program.cs` |
| Open redirect | Solo se acepta `returnUrl` local (`Url.IsLocalUrl`) | `CuentaController` |
| Secretos en el código | User-secrets en local, **variables de entorno** en la nube | `.env.example`, `README.md` |
| Datos de tarjeta | Nunca se guarda el número completo ni el CVV | `PagoService` |
| Sesión de un usuario desactivado | `SecurityStamp` revalidado cada minuto | `Program.cs`, `UsuariosController` |

## 5. Desafíos y soluciones

1. **Dos personas reservan el mismo horario a la vez.** Validar y luego insertar tiene una "ventana" entre ambas operaciones. *Solución:* transacción `SERIALIZABLE` en `CitaService.CrearAsync`. *Evidencia:* la prueba `Varias_reservas_simultaneas_del_mismo_horario_solo_dejan_una_cita` lanza 8 reservas paralelas contra SQL Server real y exactamente una gana.
2. **Azure SQL corta la conexión de forma transitoria** (por ejemplo al "despertar" una base gratuita en pausa). *Solución:* `EnableRetryOnFailure` y `CreateExecutionStrategy` — el bloque transaccional se repite completo, por eso limpia el `ChangeTracker` al inicio.
3. **El servidor corre en UTC y la clínica en hora de Lima.** Una cita a las 10:00 aparecía a otra hora. *Solución:* servicio `IReloj` que convierte a la zona horaria configurada (y que además permite fijar la hora en las pruebas).
4. **Formato de números.** Con cultura `es-ES` el decimal usa coma y la validación del navegador rechaza `50.00`. *Solución:* cultura fija `es-PE` desde la configuración.
5. **Doble clic en "Pagar".** *Solución:* índice único filtrado en la base de datos (último recurso) además de la validación en el servicio.
6. **Política de seguridad de contenido (CSP) bloquea JavaScript dentro del HTML.** Un `href="javascript:history.back()"` y los `onclick` dejaron de funcionar. *Solución:* mover el JS a archivos (`site.js`, `citas-crear.js`, `dashboard.js`) y pasar datos con atributos `data-*`.
7. **AutoMapper pasó a licencia comercial** (desde la v15, con plan comunitario gratuito). *Solución:* la clave se lee de la variable de entorno `AutoMapper__LicenseKey`; sin ella la app funciona y solo registra una advertencia.
8. **Secretos y despliegue.** *Solución:* nada sensible en Git; `.env.example` documenta cada variable.
