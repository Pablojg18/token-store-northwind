using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Gestión de clientes. DELETE no borra: aplica baja lógica (Activo = false)
/// y desactiva también su usuario, conservando el historial de ventas.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class ClientesController : ControllerBase
{
    private readonly ContextoBD _db;
    private readonly PasswordHasher<Usuario> _hasher = new();

    public ClientesController(ContextoBD db) => _db = db;

    private string? ClienteToken => User.FindFirst("customerId")?.Value;
    private string Rol => User.FindFirst("role")?.Value ?? "";
    private bool EsPersonal => Rol is "Empleado" or "Admin";

    // GET: api/clientes?q=&activos=true&p=1&size=20
    [HttpGet]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Listar([FromQuery] string? q, [FromQuery] bool activos = true,
        [FromQuery] int p = 1, [FromQuery] int size = 20)
    {
        if (p < 1) p = 1;
        size = Math.Clamp(size, 1, 50);

        var query = _db.Customers.AsNoTracking().Where(c => c.Activo == activos);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var termino = q.Trim();
            query = query.Where(c => c.CompanyName.Contains(termino) ||
                                     (c.ContactName != null && c.ContactName.Contains(termino)) ||
                                     (c.City != null && c.City.Contains(termino)));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(c => c.CompanyName)
            .Skip((p - 1) * size)
            .Take(size)
            .Select(c => new ClienteListaDto
            {
                CustomerId = c.CustomerId,
                CompanyName = c.CompanyName,
                ContactName = c.ContactName,
                City = c.City,
                Country = c.Country,
                Phone = c.Phone,
                Activo = c.Activo
            })
            .ToListAsync();

        return Ok(new PaginaDto<ClienteListaDto>
        {
            Items = items,
            Page = p,
            PageSize = size,
            Total = total,
            HasMore = p * size < total
        });
    }

    // GET: api/clientes/ABC12
    [HttpGet("{id}")]
    [Authorize]
    public async Task<IActionResult> Detalle(string id)
    {
        if (!EsPersonal && ClienteToken != id)
            return StatusCode(StatusCodes.Status403Forbidden,
                new { exito = false, mensaje = "No tienes permiso para ver este cliente." });

        var cliente = await ObtenerDetalle(id);
        return cliente is null
            ? NotFound(new { exito = false, mensaje = "El cliente no existe." })
            : Ok(cliente);
    }

    // PUT: api/clientes/ABC12
    [HttpPut("{id}")]
    [Authorize]
    public async Task<IActionResult> Editar(string id, [FromBody] ClienteEditarDto dto)
    {
        if (!EsPersonal && ClienteToken != id)
            return StatusCode(StatusCodes.Status403Forbidden,
                new { exito = false, mensaje = "No tienes permiso para editar este cliente." });

        var cliente = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id);
        if (cliente is null)
            return NotFound(new { exito = false, mensaje = "El cliente no existe." });

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.CustomerId == id);
        string? email = null;
        if (!string.IsNullOrWhiteSpace(dto.Email))
        {
            email = dto.Email.Trim().ToLowerInvariant();
            if (await _db.Usuarios.AnyAsync(u => u.Email == email && u.CustomerId != id))
                return Conflict(new { exito = false, mensaje = "Ya existe una cuenta con ese correo." });
            if (usuario is not null) usuario.Email = email;
        }

        cliente.CompanyName = dto.CompanyName.Trim();
        cliente.ContactName = dto.ContactName?.Trim();
        cliente.ContactTitle = dto.ContactTitle?.Trim();
        cliente.Address = dto.Address?.Trim();
        cliente.City = dto.City?.Trim();
        cliente.Region = dto.Region?.Trim();
        cliente.PostalCode = dto.PostalCode?.Trim();
        cliente.Country = dto.Country?.Trim();
        cliente.Phone = dto.Phone?.Trim();
        cliente.Fax = dto.Fax?.Trim();

        await _db.SaveChangesAsync();
        return Ok(new { exito = true, mensaje = "Cliente actualizado correctamente.", cliente = await ObtenerDetalle(id) });
    }

    // DELETE: api/clientes/ABC12  -> baja lógica
    [HttpDelete("{id}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> DarDeBaja(string id)
    {
        if (ClienteToken == id)
            throw new ReglaNegocioException("No puedes dar de baja tu propia cuenta.", 409);

        var cliente = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id);
        if (cliente is null)
            return NotFound(new { exito = false, mensaje = "El cliente no existe." });

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.CustomerId == id);
        var yo = User.FindFirst("sub")?.Value;
        if (usuario is not null && !string.IsNullOrWhiteSpace(yo) && usuario.Id.ToString() == yo)
            throw new ReglaNegocioException("No puedes dar de baja tu propia cuenta.", 409);

        cliente.Activo = false;
        if (usuario is not null)
        {
            usuario.Activo = false;
            usuario.SecurityStamp = Guid.NewGuid().ToString("N");
        }

        await _db.SaveChangesAsync();
        return Ok(new { exito = true, mensaje = "Cliente dado de baja. Sus ventas se conservan." });
    }

    // PATCH: api/clientes/ABC12/password — solo Admin. Restablece y desbloquea.
    [HttpPatch("{id}/password")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RestablecerPassword(string id, [FromBody] CambiarPasswordDto dto)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.CustomerId == id);
        if (usuario is null)
            return NotFound(new { exito = false, mensaje = "El cliente no tiene una cuenta asociada." });

        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
        usuario.SecurityStamp = Guid.NewGuid().ToString("N");
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;

        await _db.SaveChangesAsync();
        return Ok(new
        {
            exito = true,
            mensaje = "Contraseña restablecida. La baja del cliente, si existe, se conserva."
        });
    }

    // PATCH: api/clientes/ABC12/reactivar
    [HttpPatch("{id}/reactivar")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reactivar(string id)
    {
        var cliente = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id);
        if (cliente is null)
            return NotFound(new { exito = false, mensaje = "El cliente no existe." });

        cliente.Activo = true;
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.CustomerId == id);
        if (usuario is not null)
        {
            usuario.Activo = true;
            usuario.SecurityStamp = Guid.NewGuid().ToString("N");
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHasta = null;
        }

        await _db.SaveChangesAsync();
        return Ok(new { exito = true, mensaje = "Cliente reactivado correctamente." });
    }

    private async Task<ClienteDetalleDto?> ObtenerDetalle(string id) =>
        await _db.Customers.AsNoTracking()
            .Where(c => c.CustomerId == id)
            .Select(c => new ClienteDetalleDto
            {
                CustomerId = c.CustomerId,
                CompanyName = c.CompanyName,
                ContactName = c.ContactName,
                ContactTitle = c.ContactTitle,
                Address = c.Address,
                City = c.City,
                Region = c.Region,
                PostalCode = c.PostalCode,
                Country = c.Country,
                Phone = c.Phone,
                Fax = c.Fax,
                Activo = c.Activo,
                Email = _db.Usuarios.Where(u => u.CustomerId == c.CustomerId)
                    .Select(u => u.Email).FirstOrDefault()
            })
            .FirstOrDefaultAsync();
}
