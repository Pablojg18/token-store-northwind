using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using APIWeb.Models;
using Microsoft.IdentityModel.Tokens;

namespace APIWeb.Servicios;

/// <summary>
/// Genera JWT firmados con HS256. Los claims son los mínimos necesarios:
/// sub, email, role y, si aplica, customerId/employeeId.
/// </summary>
public sealed class ServicioToken
{
    private readonly IConfiguration _config;

    public ServicioToken(IConfiguration config) => _config = config;

    public (string Token, int Minutos) Crear(Usuario usuario)
    {
        var minutos = int.TryParse(_config["Jwt:Minutos"], out var m) && m > 0 ? m : 60;
        var clave = _config["Jwt:Key"]
            ?? throw new InvalidOperationException("Falta la configuración Jwt:Key.");

        var claims = new List<Claim>
        {
            new("sub", usuario.Id.ToString()),
            new("role", usuario.Rol),
            new("ver", usuario.SecurityStamp)
        };

        if (!string.IsNullOrWhiteSpace(usuario.CustomerId))
            claims.Add(new Claim("customerId", usuario.CustomerId));

        if (usuario.EmployeeId.HasValue)
            claims.Add(new Claim("employeeId", usuario.EmployeeId.Value.ToString()));

        var ahora = DateTime.UtcNow;
        var jwt = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            notBefore: ahora,
            expires: ahora.AddMinutes(minutos),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)),
                SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(jwt), minutos);
    }
}
