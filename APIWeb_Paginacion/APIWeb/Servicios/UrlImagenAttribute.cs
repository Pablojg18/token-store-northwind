using System.ComponentModel.DataAnnotations;

namespace APIWeb.Servicios;

/// <summary>
/// Acepta solo URLs https absolutas: evita esquemas peligrosos y contenido mixto
/// cuando la tienda se sirve por HTTPS.
/// </summary>
public sealed class UrlImagenAttribute : ValidationAttribute
{
    public UrlImagenAttribute()
        : base("La imagen debe ser un enlace https:// válido.")
    {
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null) return ValidationResult.Success;
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
            return ValidationResult.Success;

        if (texto.Length > 500 ||
            !Uri.TryCreate(texto.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
        }

        return ValidationResult.Success;
    }
}
