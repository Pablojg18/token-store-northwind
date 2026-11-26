using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Ventas: Orders + Order Details en una transacción. El cliente, el precio y
/// la fecha los decide el servidor; el front solo envía producto y cantidad.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class VentasController : ControllerBase
{
    private readonly ContextoBD _db;
    private readonly RelojCDMX _reloj;

    public VentasController(ContextoBD db, RelojCDMX reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    private string? ClienteToken => User.FindFirst("customerId")?.Value;
    private string Rol => User.FindFirst("role")?.Value ?? "";
    private bool EsPersonal => Rol is "Empleado" or "Admin";
    private int? EmpleadoToken =>
        int.TryParse(User.FindFirst("employeeId")?.Value, out var id) ? id : null;

    // POST: api/ventas
    [HttpPost]
    [Authorize(Roles = "Cliente,Empleado,Admin")]
    public async Task<IActionResult> Crear([FromBody] VentaCrearDto dto)
    {
        var clienteId = EsPersonal ? dto.ClienteId?.Trim() : ClienteToken;
        if (string.IsNullOrWhiteSpace(clienteId))
            throw new ReglaNegocioException(
                EsPersonal ? "Indica el cliente de la venta." : "Tu cuenta no tiene un cliente asociado.",
                EsPersonal ? 400 : 403);

        await using var tx = await _db.Database.BeginTransactionAsync();
        var cliente = await _db.Customers.FromSqlInterpolated(
            $"SELECT * FROM customers WHERE CustomerID = {clienteId} FOR UPDATE").AsNoTracking().FirstOrDefaultAsync();
        if (cliente is null)
            throw new ReglaNegocioException("El cliente no existe.", 404);
        if (!cliente.Activo)
            throw new ReglaNegocioException("El cliente está inactivo; no puede comprar.");

        var correoCliente = await _db.Usuarios
            .Where(u => u.CustomerId == clienteId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync();

        if (dto.Items is null || dto.Items.Count == 0)
            throw new ReglaNegocioException("Indica al menos un producto.", 400);
        if (dto.Items.Any(i => i is null))
            throw new ReglaNegocioException("Cada producto de la venta debe ser válido.", 400);

        var ids = dto.Items.Select(i => i.ProductId).ToList();
        if (ids.Count != ids.Distinct().Count())
            throw new ReglaNegocioException("No repitas productos en la misma venta. Agrupa la cantidad.", 400);

        var productos = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId);

        var lineas = new List<(Product Producto, int Cantidad)>();
        foreach (var item in dto.Items.OrderBy(i => i.ProductId))
        {
            if (!productos.TryGetValue(item.ProductId, out var producto))
                throw new ReglaNegocioException($"El producto {item.ProductId} no existe.", 404);
            if (producto.Discontinued == true)
                throw new ReglaNegocioException($"El producto {producto.ProductName} ya no está disponible.");
            if (producto.UnitPrice is null or <= 0)
                throw new ReglaNegocioException($"El producto {producto.ProductName} no tiene un precio válido.");
            if ((producto.UnitsInStock ?? 0) < item.Cantidad)
                throw new ReglaNegocioException(
                    $"Stock insuficiente para {producto.ProductName}. Disponible: {producto.UnitsInStock ?? 0}.");

            lineas.Add((producto, item.Cantidad));
        }

        var ahora = _reloj.AhoraLocal;
        var orden = new Order
        {
            CustomerId = clienteId,
            EmployeeId = EsPersonal ? EmpleadoToken : null,
            OrderDate = ahora,
            RequiredDate = ahora.AddDays(7),
            Freight = 0,
            ShipName = Truncar(cliente.CompanyName, 40),
            ShipAddress = Truncar(cliente.Address, 60),
            ShipCity = Truncar(cliente.City, 15),
            ShipRegion = Truncar(cliente.Region, 15),
            ShipPostalCode = Truncar(cliente.PostalCode, 10),
            ShipCountry = Truncar(cliente.Country, 15)
        };

        foreach (var (producto, cantidad) in lineas)
        {
            orden.OrderDetails.Add(new OrderDetail
            {
                ProductId = producto.ProductId,
                UnitPrice = producto.UnitPrice ?? 0, // Precio de la BD, nunca del front.
                Quantity = cantidad,
                Discount = 0
            });
        }

        // Actualización condicional: protege el stock si dos ventas simultáneas
        // intentan comprar las últimas unidades.
        foreach (var (producto, cantidad) in lineas)
        {
            var afectadas = await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE products SET UnitsInStock = UnitsInStock - {cantidad} WHERE ProductID = {producto.ProductId} AND UnitsInStock >= {cantidad} AND Discontinued = 0 AND UnitPrice = {producto.UnitPrice}");

            if (afectadas == 0)
                throw new ReglaNegocioException(
                    $"La disponibilidad o el precio de {producto.ProductName} cambió. Actualiza el carrito.");
        }

        await _db.Orders.AddAsync(orden);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var items = lineas.Select(l =>
        {
            var precio = l.Producto.UnitPrice ?? 0;
            return new VentaItemDto
            {
                ProductId = l.Producto.ProductId,
                Producto = l.Producto.ProductName,
                Cantidad = l.Cantidad,
                PrecioUnitario = precio,
                Subtotal = precio * l.Cantidad
            };
        }).ToList();

        var respuesta = new VentaResumenDto
        {
            VentaId = orden.OrderId,
            ClienteId = clienteId,
            Cliente = cliente.CompanyName,
            Fecha = orden.OrderDate,
            FechaTexto = _reloj.Formatear(orden.OrderDate),
            DireccionEnvio = string.Join(", ", new[] { cliente.Address, cliente.City, cliente.Country }
                .Where(parte => !string.IsNullOrWhiteSpace(parte))
                .Distinct()),
            Correo = correoCliente,
            EmpleadoId = orden.EmployeeId ?? 0,
            Items = items,
            Total = items.Sum(i => i.Subtotal)
        };

        return StatusCode(StatusCodes.Status201Created, new
        {
            exito = true,
            mensaje = "Venta registrada correctamente.",
            venta = respuesta
        });
    }

    // GET: api/ventas/mias
    [HttpGet("mias")]
    [Authorize(Roles = "Cliente")]
    public async Task<IActionResult> Mias()
    {
        if (string.IsNullOrWhiteSpace(ClienteToken))
            return Unauthorized(new { exito = false, mensaje = "Inicia sesión para continuar." });

        var ventas = await ConsultaBase()
            .Where(o => o.CustomerId == ClienteToken)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        return Ok(ventas.Select(v => Mapear(v)).ToList());
    }

    // GET: api/ventas?clienteId=&desde=&hasta=&p=1&size=20
    [HttpGet]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Listar([FromQuery] string? clienteId,
        [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
        [FromQuery] int p = 1, [FromQuery] int size = 20)
    {
        if (p < 1) p = 1;
        size = Math.Clamp(size, 1, 50);

        var query = ConsultaBase();
        if (!string.IsNullOrWhiteSpace(clienteId))
            query = query.Where(o => o.CustomerId == clienteId.Trim());
        if (desde.HasValue) query = query.Where(o => o.OrderDate >= desde.Value);
        if (hasta.HasValue) query = query.Where(o => o.OrderDate <= hasta.Value);

        var total = await query.CountAsync();
        var ventas = await query
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.OrderId)
            .Skip((p - 1) * size)
            .Take(size)
            .ToListAsync();

        return Ok(new PaginaDto<VentaResumenDto>
        {
            Items = ventas.Select(v => Mapear(v)).ToList(),
            Page = p,
            PageSize = size,
            Total = total,
            HasMore = p * size < total
        });
    }

    // GET: api/ventas/5
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> Detalle(int id)
    {
        var venta = await ConsultaBase().FirstOrDefaultAsync(o => o.OrderId == id);
        if (venta is null)
            return NotFound(new { exito = false, mensaje = "La venta no existe." });

        // IDOR: un cliente solo ve sus propias ventas.
        if (!EsPersonal && venta.CustomerId != ClienteToken)
            return NotFound(new { exito = false, mensaje = "La venta no existe." });

        return Ok(Mapear(venta));
    }

    private IQueryable<Order> ConsultaBase() => _db.Orders.AsNoTracking()
        .Include(o => o.Customer)
        .Include(o => o.OrderDetails)
            .ThenInclude(d => d.Product);

    private static string? Truncar(string? valor, int max) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim()[..Math.Min(valor.Trim().Length, max)];

    private VentaResumenDto Mapear(Order o, Customer? cliente = null)
    {
        var items = o.OrderDetails.Select(d => new VentaItemDto
        {
            ProductId = d.ProductId,
            Producto = d.Product?.ProductName ?? $"Producto {d.ProductId}",
            Cantidad = d.Quantity,
            PrecioUnitario = d.UnitPrice,
            Subtotal = d.UnitPrice * d.Quantity
        }).ToList();

        return new VentaResumenDto
        {
            VentaId = o.OrderId,
            ClienteId = o.CustomerId,
            Cliente = cliente?.CompanyName ?? o.Customer?.CompanyName ?? "",
            Fecha = o.OrderDate,
            FechaTexto = _reloj.Formatear(o.OrderDate),
            DireccionEnvio = o.ShipAddress,
            EmpleadoId = o.EmployeeId ?? 0,
            Items = items,
            Total = items.Sum(i => i.Subtotal)
        };
    }
}
