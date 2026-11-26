using System.ComponentModel.DataAnnotations;
using APIWeb.Servicios;

namespace APIWeb.DTOs;

public sealed class RegistroClienteDto
{
    [Required(ErrorMessage = "La empresa es obligatoria.")]
    [StringLength(40, ErrorMessage = "La empresa no puede superar los 40 caracteres.")]
    [SinHtml]
    public string Empresa { get; set; } = null!;

    [StringLength(30, ErrorMessage = "El contacto no puede superar los 30 caracteres.")]
    [SinHtml]
    [Required(ErrorMessage = "Tu nombre completo es obligatorio.")]
    public string? Contacto { get; set; }

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(100)]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [RegularExpression(@"^(?=.*[A-Z])(?=.*\d).{8,}$",
        ErrorMessage = "La contraseña debe tener al menos 8 caracteres, una mayúscula y un número.")]
    [StringLength(128, ErrorMessage = "La contraseña no puede superar los 128 caracteres.")]
    public string Password { get; set; } = null!;

    [StringLength(60)]
    [SinHtml]
    [Required(ErrorMessage = "La dirección es obligatoria.")]
    public string? Direccion { get; set; }

    [StringLength(15)]
    [SinHtml]
    [Required(ErrorMessage = "La ciudad es obligatoria.")]
    public string? Ciudad { get; set; }

    [StringLength(15)]
    [SinHtml]
    [Required(ErrorMessage = "El país es obligatorio.")]
    public string? Pais { get; set; }

    [StringLength(24)]
    [SinHtml]
    [Required(ErrorMessage = "El teléfono es obligatorio.")]
    public string? Telefono { get; set; }

    [Required(ErrorMessage = "Completa el captcha.")]
    public string CaptchaId { get; set; } = null!;

    [Required(ErrorMessage = "Responde el captcha.")]
    public string CaptchaRespuesta { get; set; } = null!;
}

public sealed class LoginDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;

    [Required]
    [StringLength(128, ErrorMessage = "La contraseña no puede superar los 128 caracteres.")]
    public string Password { get; set; } = null!;

    [Required(ErrorMessage = "Completa el captcha.")]
    public string CaptchaId { get; set; } = null!;

    [Required(ErrorMessage = "Responde el captcha.")]
    public string CaptchaRespuesta { get; set; } = null!;
}

public sealed class RegistroPersonalDto
{
    [Required]
    [EmailAddress]
    [StringLength(100)]
    public string Email { get; set; } = null!;

    [Required]
    [RegularExpression(@"^(?=.*[A-Z])(?=.*\d).{8,}$",
        ErrorMessage = "La contraseña debe tener al menos 8 caracteres, una mayúscula y un número.")]
    [StringLength(128, ErrorMessage = "La contraseña no puede superar los 128 caracteres.")]
    public string Password { get; set; } = null!;

    [Required]
    [StringLength(10, ErrorMessage = "El nombre no puede superar los 10 caracteres.")]
    [SinHtml]
    public string Nombre { get; set; } = null!;

    [Required]
    [StringLength(20, ErrorMessage = "El apellido no puede superar los 20 caracteres.")]
    [SinHtml]
    public string Apellido { get; set; } = null!;

    [StringLength(30)]
    [SinHtml]
    public string? Titulo { get; set; }

    [StringLength(24)]
    [SinHtml]
    public string? Telefono { get; set; }
}

public sealed class PerfilDto
{
    public int Id { get; set; }
    public string Email { get; set; } = null!;
    public string Rol { get; set; } = null!;
    public string Nombre { get; set; } = null!;
    public string? NombreEmpleado { get; set; }
    public string? ApellidoEmpleado { get; set; }
    public string? CustomerId { get; set; }
    public int? EmployeeId { get; set; }
    public string? Empresa { get; set; }
    public string? Contacto { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public string? Pais { get; set; }
    public string? Telefono { get; set; }
    public string? Titulo { get; set; }
}

/// <summary>
/// Edición del perfil propio. El rol y las claves foráneas nunca se envían.
/// Según el rol se aplican los campos de Customer o de Employee.
/// </summary>
public sealed class PerfilActualizarDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(100)]
    public string Email { get; set; } = null!;

    [StringLength(40)]
    [SinHtml]
    public string? Empresa { get; set; }

    [StringLength(30)]
    [SinHtml]
    public string? Contacto { get; set; }

    [StringLength(60)]
    [SinHtml]
    public string? Direccion { get; set; }

    [StringLength(15)]
    [SinHtml]
    public string? Ciudad { get; set; }

    [StringLength(15)]
    [SinHtml]
    public string? Pais { get; set; }

    [StringLength(24)]
    [SinHtml]
    public string? Telefono { get; set; }

    [StringLength(10)]
    [SinHtml]
    public string? Nombre { get; set; }

    [StringLength(20)]
    [SinHtml]
    public string? Apellido { get; set; }

    [StringLength(30)]
    [SinHtml]
    public string? Titulo { get; set; }
}

/// <summary>
/// Edición de un empleado hecha por un Admin. Solo datos personales: nunca
/// incluye rol, claves foráneas, contraseña ni estado de la cuenta.
/// </summary>
public sealed class PerfilEmpleadoAdminDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [StringLength(100)]
    public string Email { get; set; } = null!;

    [StringLength(10)]
    [SinHtml]
    public string? Nombre { get; set; }

    [StringLength(20)]
    [SinHtml]
    public string? Apellido { get; set; }

    [StringLength(30)]
    [SinHtml]
    public string? Titulo { get; set; }

    [StringLength(24)]
    [SinHtml]
    public string? Telefono { get; set; }
}

/// <summary>
/// Cambio de contraseña: la del propio usuario o un reseteo hecho por Admin.
/// </summary>
public sealed class CambiarPasswordDto
{
    // Obligatoria en el cambio propio; se omite cuando un Admin restablece la clave.
    public string? PasswordActual { get; set; }

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [RegularExpression(@"^(?=.*[A-Z])(?=.*\d).{8,}$",
        ErrorMessage = "La contraseña debe tener al menos 8 caracteres, una mayúscula y un número.")]
    [StringLength(128, ErrorMessage = "La contraseña no puede superar los 128 caracteres.")]
    public string Password { get; set; } = null!;
}
