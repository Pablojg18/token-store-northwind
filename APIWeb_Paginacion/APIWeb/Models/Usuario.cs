namespace APIWeb.Models;

/// <summary>
/// Tabla nueva Usuarios: añade autenticación y roles a Northwind.
/// La contraseña nunca se guarda en texto plano: se almacena PasswordHash.
/// </summary>
public partial class Usuario
{
    public int Id { get; set; }

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string Rol { get; set; } = null!;

    public string? CustomerId { get; set; }

    public int? EmployeeId { get; set; }

    public bool Activo { get; set; } = true;

    public int IntentosFallidos { get; set; }

    public DateTime? BloqueadoHasta { get; set; }

    public DateTime FechaCreacion { get; set; }
}
