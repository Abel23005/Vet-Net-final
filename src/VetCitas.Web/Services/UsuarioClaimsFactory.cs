using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetCitas.Web.Models.Entities;

namespace VetCitas.Web.Services;

/// <summary>
/// Agrega el nombre completo a la cookie de sesión. Así la interfaz puede saludar por el nombre
/// ("Buenos días, María") sin consultar la base de datos en cada página.
/// La cookie se regenera cada minuto (SecurityStampValidator), por lo que un cambio de nombre se refleja solo.
/// </summary>
public class UsuarioClaimsFactory(
    UserManager<Usuario> usuarios,
    RoleManager<IdentityRole> roles,
    IOptions<IdentityOptions> opciones)
    : UserClaimsPrincipalFactory<Usuario, IdentityRole>(usuarios, roles, opciones)
{
    public const string TipoNombreCompleto = "nombre_completo";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario usuario)
    {
        var identidad = await base.GenerateClaimsAsync(usuario);
        identidad.AddClaim(new Claim(TipoNombreCompleto, usuario.NombreCompleto));
        return identidad;
    }
}
