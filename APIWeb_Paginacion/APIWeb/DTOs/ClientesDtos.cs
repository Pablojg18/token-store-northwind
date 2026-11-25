using System.ComponentModel.DataAnnotations;
using APIWeb.Servicios;

namespace APIWeb.DTOs;

public sealed class ClienteListaDto
{
    public string CustomerId { get; set; } = null!;
    public string CompanyName { get; set; } = null!;
    public string? ContactName { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Phone { get; set; }
    public bool Activo { get; set; }
}

public sealed class ClienteDetalleDto
{
    public string CustomerId { get; set; } = null!;
    public string CompanyName { get; set; } = null!;
    public string? ContactName { get; set; }
    public string? ContactTitle { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Region { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public bool Activo { get; set; }
    public string? Email { get; set; }
}

public sealed class ClienteEditarDto
{
    [Required]
    [StringLength(40)]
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

    [EmailAddress]
    [StringLength(100)]
    public string? Email { get; set; }
}

public sealed class PaginaDto<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
    public bool HasMore { get; set; }
}
