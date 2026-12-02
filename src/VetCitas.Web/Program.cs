using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetCitas.Web.Configuration;
using VetCitas.Web.Data;
using VetCitas.Web.Mapping;
using VetCitas.Web.Models.Entities;
using VetCitas.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// 1. CONFIGURACIÓN. Ningún secreto va en el código ni en el repositorio. Orden de prioridad (de menor a mayor):
//    appsettings.json < appsettings.{Entorno}.json < user-secrets (solo desarrollo) < VARIABLES DE ENTORNO.
//    En la nube se usan variables de entorno, por ejemplo: ConnectionStrings__Default, Seed__AdminPassword.
// ---------------------------------------------------------------------------------------------
builder.Services.AddOptions<ClinicaOptions>()
    .Bind(builder.Configuration.GetSection(ClinicaOptions.Seccion))
    .ValidateDataAnnotations()
    .ValidateOnStart(); // si la configuración es inválida, la app falla al iniciar y no más tarde en medio de una petición
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.Seccion));

var cadenaConexion = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Falta la cadena de conexión 'ConnectionStrings:Default'. Defínela con user-secrets o con la variable de entorno ConnectionStrings__Default.");

// ---------------------------------------------------------------------------------------------
// 2. BASE DE DATOS (SQL Server con Entity Framework Core)
// ---------------------------------------------------------------------------------------------
builder.Services.AddDbContext<AppDbContext>(opciones =>
    // EnableRetryOnFailure: Azure SQL puede cortar la conexión unos segundos (por ejemplo al "despertar"). Se reintenta solo.
    opciones.UseSqlServer(cadenaConexion, sql => sql.EnableRetryOnFailure(maxRetryCount: 5)));

// ---------------------------------------------------------------------------------------------
// 3. AUTENTICACIÓN Y ROLES (ASP.NET Core Identity con cookie)
// ---------------------------------------------------------------------------------------------
builder.Services.AddIdentity<Usuario, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = true;
        o.Password.RequireUppercase = true;
        o.Password.RequireLowercase = true;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        // Bloqueo temporal tras 5 intentos fallidos: frena los ataques de fuerza bruta contra las contraseñas.
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddClaimsPrincipalFactory<UsuarioClaimsFactory>() // agrega el nombre completo a la sesión (se usa en la interfaz)
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Cuenta/Ingresar";
    o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    o.Cookie.Name = "VetCitas.Auth";
    o.Cookie.HttpOnly = true; // JavaScript no puede leer la cookie (mitiga robo por XSS)
    o.Cookie.SameSite = SameSiteMode.Lax;
    // En producción la cookie solo viaja por HTTPS; en desarrollo se permite HTTP en localhost.
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(2);
    o.SlidingExpiration = true;
});

// Cada minuto se revalida el "security stamp": si un administrador desactiva a un usuario o cambia su rol,
// su sesión abierta deja de ser válida casi de inmediato.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// Política por defecto: TODO requiere sesión iniciada salvo lo marcado con [AllowAnonymous].
// Es más seguro que proteger endpoint por endpoint, donde un olvido deja una puerta abierta.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// ---------------------------------------------------------------------------------------------
// 4. MVC, AUTOMAPPER Y SERVICIOS DE NEGOCIO
// ---------------------------------------------------------------------------------------------
builder.Services.AddControllersWithViews(o =>
    // Protección CSRF automática en todos los POST: el formulario debe traer el token generado por el servidor.
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddAutoMapper(cfg =>
{
    // AutoMapper 15+ pide una licencia (hay plan gratuito Community). Llega por variable de entorno; es opcional en desarrollo.
    cfg.LicenseKey = builder.Configuration["AutoMapper:LicenseKey"];
    cfg.AddProfile<MappingProfile>();
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IReloj, RelojClinica>();
builder.Services.AddSingleton<IPasarelaPago, PasarelaPagoSimulada>();
builder.Services.AddScoped<ICitaService, CitaService>();
builder.Services.AddScoped<IMascotaService, MascotaService>();
builder.Services.AddScoped<ICatalogoService, CatalogoService>();
builder.Services.AddScoped<IPagoService, PagoService>();
builder.Services.AddScoped<IReporteService, ReporteService>();

builder.Services.AddHealthChecks();

// Detrás de Azure/Docker el HTTPS lo termina el proxy; sin esto la app creería que todo llega por HTTP.
if (string.Equals(builder.Configuration["ASPNETCORE_FORWARDEDHEADERS_ENABLED"], "true", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });
}

var app = builder.Build();

// ---------------------------------------------------------------------------------------------
// 5. CULTURA. Fija formato de números/fechas/moneda (la nube corre en inglés/UTC por defecto).
// ---------------------------------------------------------------------------------------------
var cultura = new CultureInfo(app.Services.GetRequiredService<IOptions<ClinicaOptions>>().Value.Cultura);
var localizacion = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = [cultura],
    SupportedUICultures = [cultura]
};
localizacion.RequestCultureProviders.Clear(); // ignora el idioma del navegador: todos ven el mismo formato
app.UseRequestLocalization(localizacion);

// ---------------------------------------------------------------------------------------------
// 6. PIPELINE HTTP (el orden importa: cada petición pasa por estos pasos de arriba hacia abajo)
// ---------------------------------------------------------------------------------------------
if (Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED")?.ToLowerInvariant() == "true")
    app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error"); // el usuario ve una página amable, nunca el detalle técnico del error
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?codigo={0}");

app.UseHttpsRedirection();

// Cabeceras de seguridad: bloquean que otro sitio meta esta web en un iframe (clickjacking),
// que el navegador "adivine" tipos de archivo y restringen de dónde se puede cargar código JavaScript.
app.Use(async (contexto, siguiente) =>
{
    var h = contexto.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    // Las tipografías vienen de Google Fonts (hoja de estilos + archivos de fuente); los gráficos, de jsDelivr.
    h["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await siguiente();
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous(); // css/js/imágenes públicos (la política por defecto los bloquearía)
app.MapHealthChecks("/health").AllowAnonymous(); // lo usa la nube para saber si la app está viva

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ---------------------------------------------------------------------------------------------
// 7. BASE DE DATOS LISTA AL ARRANCAR: aplica migraciones pendientes y carga los datos iniciales.
//    Se puede apagar con Database__MigrateOnStartup=false (por ejemplo si las migraciones se aplican a mano).
// ---------------------------------------------------------------------------------------------
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await using var alcance = app.Services.CreateAsyncScope();
    await DbSeeder.InicializarAsync(alcance.ServiceProvider);
}

app.Run();

// Permite que el proyecto de pruebas use WebApplicationFactory<Program>.
public partial class Program;
