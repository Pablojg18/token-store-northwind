using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace APIWeb.Controllers;

/// <summary>
/// Catálogo público de categorías; altas y cambios solo para Empleado/Admin.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CategoriesController : ControllerBase
{
    private readonly ContextoBD _db;

    public CategoriesController(ContextoBD db) => _db = db;

    // GET: api/categories — DTO ligero con descripción, sin imagen binaria.
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<object>>> GetAll() =>
        Ok(await _db.Categories.AsNoTracking()
            .OrderBy(c => c.CategoryId)
            .Select(c => new { c.CategoryId, c.CategoryName, c.Description })
            .ToListAsync());

    // GET: api/categories/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<object>> GetById(int id)
    {
        var categoria = await _db.Categories.AsNoTracking()
            .Where(c => c.CategoryId == id)
            .Select(c => new { c.CategoryId, c.CategoryName, c.Description })
            .FirstOrDefaultAsync();

        return categoria is null
            ? NotFound(new { exito = false, mensaje = "Categoría no encontrada." })
            : Ok(categoria);
    }

    // POST: api/categories
    [HttpPost]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<ActionResult<object>> Create([FromBody] CategoriaGuardarDto dto)
    {
        var nombre = dto.CategoryName.Trim();
        if (await _db.Categories.AnyAsync(c => c.CategoryName == nombre))
            return Conflict(new { exito = false, mensaje = "Ya existe una categoría con ese nombre." });

        var categoria = new Category
        {
            CategoryName = nombre,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim()
        };

        _db.Categories.Add(categoria);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is MySqlException { Number: 1062 })
        {
            return Conflict(new { exito = false, mensaje = "No se pudo crear la categoría. El nombre ya existe." });
        }

        return CreatedAtAction(nameof(GetById), new { id = categoria.CategoryId },
            new { categoria.CategoryId, categoria.CategoryName, categoria.Description });
    }

    // PUT: api/categories/5
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] CategoriaGuardarDto dto)
    {
        var existing = await _db.Categories.FindAsync(id);
        if (existing is null)
            return NotFound(new { exito = false, mensaje = "Categoría no encontrada." });

        var nombre = dto.CategoryName.Trim();
        if (await _db.Categories.AnyAsync(c => c.CategoryName == nombre && c.CategoryId != id))
            return Conflict(new { exito = false, mensaje = "Ya existe una categoría con ese nombre." });

        existing.CategoryName = nombre;
        existing.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is MySqlException { Number: 1062 })
        {
            return Conflict(new { exito = false, mensaje = "No se pudo actualizar la categoría. El nombre ya existe." });
        }

        return NoContent();
    }

    // DELETE: api/categories/5
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        _ = await _db.Categories.FindAsync(id)
            ?? throw new ReglaNegocioException("La categoría no existe.", 404);

        // Regla de negocio: no se eliminan físicamente catálogos de apoyo.
        throw new ReglaNegocioException(
            "Las categorías no se eliminan. Edita el nombre o da de baja sus productos.", 409);
    }
}
