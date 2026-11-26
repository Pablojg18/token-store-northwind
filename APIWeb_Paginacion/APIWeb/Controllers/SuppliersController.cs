using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Proveedores del catálogo. El listado público alimenta el selector de productos;
/// las altas y cambios quedan reservados a Empleado/Admin.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SuppliersController : ControllerBase
{
    private readonly ContextoBD _db;

    public SuppliersController(ContextoBD db) => _db = db;

    // GET: api/suppliers
    [HttpGet]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Listar() => Ok(await _db.Suppliers.AsNoTracking()
        .OrderBy(s => s.CompanyName)
        .Select(s => new
        {
            s.SupplierId,
            s.CompanyName,
            s.ContactName,
            s.ContactTitle,
            s.City,
            s.Country,
            s.Phone,
            s.HomePage
        })
        .ToListAsync());

    // GET: api/suppliers/5
    [HttpGet("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Detalle(int id)
    {
        var proveedor = await _db.Suppliers.AsNoTracking()
            .Where(s => s.SupplierId == id)
            .Select(s => new
            {
                s.SupplierId,
                s.CompanyName,
                s.ContactName,
                s.ContactTitle,
                s.Address,
                s.City,
                s.Region,
                s.PostalCode,
                s.Country,
                s.Phone,
                s.Fax,
                s.HomePage
            })
            .FirstOrDefaultAsync();

        return proveedor is null
            ? NotFound(new { exito = false, mensaje = "Proveedor no encontrado." })
            : Ok(proveedor);
    }

    // POST: api/suppliers
    [HttpPost]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Crear([FromBody] ProveedorGuardarDto dto)
    {
        var nombre = dto.CompanyName.Trim();
        if (await _db.Suppliers.AnyAsync(s => s.CompanyName == nombre))
            return Conflict(new { exito = false, mensaje = "Ya existe un proveedor con ese nombre." });

        var proveedor = new Supplier();
        Aplicar(proveedor, dto);

        _db.Suppliers.Add(proveedor);
        await _db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created,
            new { exito = true, mensaje = "Proveedor agregado correctamente.", supplierId = proveedor.SupplierId });
    }

    // PUT: api/suppliers/5
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Editar(int id, [FromBody] ProveedorGuardarDto dto)
    {
        var proveedor = await _db.Suppliers.FindAsync(id);
        if (proveedor is null)
            return NotFound(new { exito = false, mensaje = "Proveedor no encontrado." });

        var nombre = dto.CompanyName.Trim();
        if (await _db.Suppliers.AnyAsync(s => s.CompanyName == nombre && s.SupplierId != id))
            return Conflict(new { exito = false, mensaje = "Ya existe un proveedor con ese nombre." });

        Aplicar(proveedor, dto);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE: api/suppliers/5
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Eliminar(int id)
    {
        _ = await _db.Suppliers.FindAsync(id)
            ?? throw new ReglaNegocioException("El proveedor no existe.", 404);

        // Regla de negocio: los proveedores no se borran; se conserva el historial.
        throw new ReglaNegocioException(
            "Los proveedores no se eliminan. Edita sus datos o da de baja sus productos.", 409);
    }

    private static void Aplicar(Supplier proveedor, ProveedorGuardarDto dto)
    {
        proveedor.CompanyName = dto.CompanyName.Trim();
        proveedor.ContactName = dto.ContactName?.Trim();
        proveedor.ContactTitle = dto.ContactTitle?.Trim();
        proveedor.Address = dto.Address?.Trim();
        proveedor.City = dto.City?.Trim();
        proveedor.Region = dto.Region?.Trim();
        proveedor.PostalCode = dto.PostalCode?.Trim();
        proveedor.Country = dto.Country?.Trim();
        proveedor.Phone = dto.Phone?.Trim();
        proveedor.Fax = dto.Fax?.Trim();
        proveedor.HomePage = string.IsNullOrWhiteSpace(dto.HomePage) ? null : dto.HomePage.Trim();
    }
}
