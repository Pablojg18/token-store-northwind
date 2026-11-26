using APIWeb.Data;
using APIWeb.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Servicios;

public static class SeguridadSesion
{
    public const string CookiePagina = "__Host-tokenstore";
    public static readonly Dictionary<string, string[]> Paginas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/index.html"] = ["Empleado", "Admin"],
        ["/clientes.html"] = ["Empleado", "Admin"],
        ["/ventas.html"] = ["Empleado", "Admin"],
        ["/empleados.html"] = ["Empleado", "Admin"],
        ["/perfil.html"] = ["Cliente", "Empleado", "Admin"],
        ["/mis-compras.html"] = ["Cliente"]
    };

    public static CookieOptions OpcionesCookie(int minutos) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict,
        Path = "/", MaxAge = TimeSpan.FromMinutes(minutos), IsEssential = true
    };

    public static void GuardarCookie(HttpResponse respuesta, string token, int minutos) =>
        respuesta.Cookies.Append(CookiePagina, token, OpcionesCookie(minutos));

    public static void BorrarCookie(HttpResponse respuesta) =>
        respuesta.Cookies.Delete(CookiePagina, OpcionesCookie(0));

    public static async Task ValidarToken(TokenValidatedContext contexto)
    {
        var principal = contexto.Principal!;
        if (!int.TryParse(principal.FindFirst("sub")?.Value, out var id))
        {
            contexto.Fail("Sesión inválida.");
            return;
        }
        var db = contexto.HttpContext.RequestServices.GetRequiredService<ContextoBD>();
        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id,
            contexto.HttpContext.RequestAborted);
        if (usuario is null || !usuario.Activo ||
            usuario.SecurityStamp != principal.FindFirst("ver")?.Value ||
            usuario.Rol != principal.FindFirst("role")?.Value ||
            usuario.CustomerId != principal.FindFirst("customerId")?.Value ||
            usuario.EmployeeId?.ToString() != principal.FindFirst("employeeId")?.Value)
        {
            contexto.Fail("La sesión terminó. Inicia sesión de nuevo.");
            return;
        }
        var vinculoValido = usuario.Rol switch
        {
            "Cliente" => usuario.CustomerId is not null && await db.Customers.AnyAsync(
                c => c.CustomerId == usuario.CustomerId && c.Activo, contexto.HttpContext.RequestAborted),
            "Empleado" or "Admin" => usuario.EmployeeId.HasValue && await db.Employees.AnyAsync(
                e => e.EmployeeId == usuario.EmployeeId, contexto.HttpContext.RequestAborted),
            _ => false
        };
        if (!vinculoValido) contexto.Fail("La cuenta no tiene un registro activo asociado.");
    }
}
