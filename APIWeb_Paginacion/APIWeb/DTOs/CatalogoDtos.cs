using System.ComponentModel.DataAnnotations;
using APIWeb.Servicios;

namespace APIWeb.DTOs;

/// <summary>
/// Entrada del CRUD de productos. Sustituye al enlace directo de la entidad EF:
/// así podemos validar cada campo y devolver el error asociado.
/// </summary>
public sealed class ProductoGuardarDto
{
    [Required(ErrorMessage = "El nombre del producto es obligatorio.")]
    [StringLength(40, ErrorMessage = "El nombre no puede superar los 40 caracteres.")]
    [SinHtml]
    public string ProductName { get; set; } = null!;

    public int? SupplierId { get; set; }

    public int? CategoryId { get; set; }

    [StringLength(20, ErrorMessage = "La presentación no puede superar los 20 caracteres.")]
    [SinHtml]
    public string? QuantityPerUnit { get; set; }

    [Required(ErrorMessage = "El precio es obligatorio.")]
    [Range(0.01, 999999999999999, ErrorMessage = "El precio debe ser mayor que cero.")]
    public decimal? UnitPrice { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Las existencias no pueden ser negativas.")]
    public int? UnitsInStock { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Las unidades en pedido no pueden ser negativas.")]
    public int? UnitsOnOrder { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "El nivel de reposición no puede ser negativo.")]
    public int? ReorderLevel { get; set; }

    public bool? Discontinued { get; set; }

    [StringLength(500, ErrorMessage = "El enlace de la imagen no puede superar los 500 caracteres.")]
    [UrlImagen]
    public string? ImageUrl { get; set; }
}

public sealed class CategoriaGuardarDto
{
    [Required(ErrorMessage = "El nombre de la categoría es obligatorio.")]
    [StringLength(15, ErrorMessage = "El nombre no puede superar los 15 caracteres.")]
    [SinHtml]
    public string CategoryName { get; set; } = null!;

    [StringLength(300, ErrorMessage = "La descripción no puede superar los 300 caracteres.")]
    [SinHtml]
    public string? Description { get; set; }
}

public sealed class ProveedorGuardarDto
{
    [Required(ErrorMessage = "El nombre del proveedor es obligatorio.")]
    [StringLength(40, ErrorMessage = "El nombre no puede superar los 40 caracteres.")]
    [SinHtml]
    public string CompanyName { get; set; } = null!;

    [StringLength(30)]
    [SinHtml]
    public string? ContactName { get; set; }

    [StringLength(30)]
    [SinHtml]
    public string? ContactTitle { get; set; }

    [StringLength(60)]
    [SinHtml]
    public string? Address { get; set; }

    [StringLength(15)]
    [SinHtml]
    public string? City { get; set; }

    [StringLength(15)]
    [SinHtml]
    public string? Region { get; set; }

    [StringLength(10)]
    [SinHtml]
    public string? PostalCode { get; set; }

    [StringLength(15)]
    [SinHtml]
    public string? Country { get; set; }

    [StringLength(24)]
    [SinHtml]
    public string? Phone { get; set; }

    [StringLength(24)]
    [SinHtml]
    public string? Fax { get; set; }

    [UrlImagen]
    [StringLength(500)]
    public string? HomePage { get; set; }
}
