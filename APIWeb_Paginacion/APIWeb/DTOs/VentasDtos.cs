using System.ComponentModel.DataAnnotations;

namespace APIWeb.DTOs;

public sealed class VentaCrearDto
{
    [Required(ErrorMessage = "Indica al menos un producto.")]
    [MinLength(1, ErrorMessage = "Indica al menos un producto.")]
    [MaxLength(100, ErrorMessage = "La venta no puede tener más de 100 productos distintos.")]
    public List<ItemVentaDto> Items { get; set; } = new();

    // Solo lo usa Empleado/Admin para vender a nombre de un cliente.
    // Un Cliente jamás puede elegir otro CustomerId: se toma del token.
    [StringLength(5)]
    public string? ClienteId { get; set; }
}

public sealed class ItemVentaDto
{
    [Range(1, int.MaxValue, ErrorMessage = "El producto no es válido.")]
    public int ProductId { get; set; }

    [Range(1, 50, ErrorMessage = "La cantidad debe estar entre 1 y 50.")]
    public int Cantidad { get; set; }
}

public sealed class VentaItemDto
{
    public int ProductId { get; set; }
    public string Producto { get; set; } = null!;
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class VentaResumenDto
{
    public int VentaId { get; set; }
    public string? ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public DateTime? Fecha { get; set; }

    /// <summary>Fecha ya formateada en hora de CDMX para el ticket.</summary>
    public string FechaTexto { get; set; } = "—";
    public string? DireccionEnvio { get; set; }
    public string? Correo { get; set; }
    public int EmpleadoId { get; set; }
    public decimal Total { get; set; }
    public List<VentaItemDto> Items { get; set; } = new();
}
