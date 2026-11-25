using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Catálogo público (buscar y detalle) y CRUD restringido a Empleado/Admin.
/// Las entradas usan DTOs para validar campo por campo antes de tocar EF.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProductsController : ControllerBase
{
    private const int MaxPageSize = 48;

    private readonly ContextoBD _db;

    public ProductsController(ContextoBD db) => _db = db;

    // GET: api/products
    [HttpGet]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<ActionResult<IEnumerable<Product>>> GetAll() =>
        Ok(await _db.Products.AsNoTracking().OrderBy(p => p.ProductId).ToListAsync());

    // GET: api/products/buscar?q=chai&p=1&size=24
    [HttpGet("buscar")]
    [AllowAnonymous]
    public async Task<IActionResult> Buscar([FromQuery] string? q, [FromQuery] int p = 1, [FromQuery] int size = 24)
    {
        if (p < 1) p = 1;
        size = Math.Clamp(size, 1, MaxPageSize);

        var query = _db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var termino = q.Trim();
            query = query.Where(x => x.ProductName.Contains(termino) ||
                                     x.Category != null && x.Category.CategoryName.Contains(termino));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(x => x.ProductId)
            .Skip((p - 1) * size)
            .Take(size)
            .Select(x => new
            {
                x.ProductId,
                x.ProductName,
                x.QuantityPerUnit,
                x.UnitPrice,
                x.UnitsInStock,
                x.Discontinued,
                x.ImageUrl,
                Categoria = x.Category == null ? null : x.Category.CategoryName,
                Proveedor = x.Supplier == null ? null : x.Supplier.CompanyName
            })
            .ToListAsync();

        return Ok(new
        {
            page = p,
            pageSize = size,
            total,
            hasMore = p * size < total,
            items
        });
    }

    // GET: api/products/5
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await _db.Products.AsNoTracking()
            .Where(p => p.ProductId == id)
            .Select(p => new
            {
                p.ProductId,
                p.ProductName,
                p.QuantityPerUnit,
                p.UnitPrice,
                p.UnitsInStock,
                p.Discontinued,
                p.ImageUrl,
                Categoria = p.Category == null ? null : p.Category.CategoryName,
                DescripcionCategoria = p.Category == null ? null : p.Category.Description,
                Proveedor = p.Supplier == null ? null : p.Supplier.CompanyName
            })
            .FirstOrDefaultAsync();

        return product is null
            ? NotFound(new { exito = false, mensaje = "Producto no encontrado." })
            : Ok(product);
    }

    // POST: api/products
    [HttpPost]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<ActionResult<Product>> Create([FromBody] ProductoGuardarDto dto)
    {
        var nombre = dto.ProductName.Trim();
        if (await _db.Products.AnyAsync(p => p.ProductName == nombre))
            return Conflict(new { exito = false, mensaje = "Ya existe un producto con ese nombre." });

        var producto = new Product();
        Aplicar(producto, dto);

        _db.Products.Add(producto);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { exito = false, mensaje = "No se pudo crear el producto. Verifica la categoría y el proveedor." });
        }

        return CreatedAtAction(nameof(GetById), new { id = producto.ProductId }, producto);
    }

    // PUT: api/products/5
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] ProductoGuardarDto dto)
    {
        var existing = await _db.Products.FindAsync(id);
        if (existing is null)
            return NotFound(new { exito = false, mensaje = "Producto no encontrado." });

        var nombre = dto.ProductName.Trim();
        if (await _db.Products.AnyAsync(p => p.ProductName == nombre && p.ProductId != id))
            return Conflict(new { exito = false, mensaje = "Ya existe un producto con ese nombre." });

        Aplicar(existing, dto);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { exito = false, mensaje = "No se pudo actualizar el producto. Verifica la categoría y el proveedor." });
        }

        return NoContent();
    }

    // DELETE: api/products/5
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = await _db.Products.FindAsync(id);
        if (existing is null)
            return NotFound(new { exito = false, mensaje = "Producto no encontrado." });

        // Regla de negocio: nunca se borra un producto. Se da de baja lógicamente
        // para conservar el historial de ventas y la integridad referencial.
        existing.Discontinued = true;
        await _db.SaveChangesAsync();
        return Ok(new
        {
            exito = true,
            mensaje = "Producto dado de baja: quedó descontinuado y no se puede vender."
        });
    }

    private static void Aplicar(Product producto, ProductoGuardarDto dto)
    {
        producto.ProductName = dto.ProductName.Trim();
        producto.SupplierId = dto.SupplierId;
        producto.CategoryId = dto.CategoryId;
        producto.QuantityPerUnit = string.IsNullOrWhiteSpace(dto.QuantityPerUnit) ? null : dto.QuantityPerUnit.Trim();
        producto.UnitPrice = dto.UnitPrice;
        producto.UnitsInStock = dto.UnitsInStock;
        producto.UnitsOnOrder = dto.UnitsOnOrder;
        producto.ReorderLevel = dto.ReorderLevel;
        producto.Discontinued = dto.Discontinued ?? false;
        producto.ImageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl) ? null : dto.ImageUrl.Trim();
    }
}
