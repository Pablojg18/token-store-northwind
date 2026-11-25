using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace APIWeb.Servicios;

/// <summary>
/// Rechaza entradas que parecen HTML o JavaScript. Es la primera capa contra XSS:
/// se valida en el servidor, aunque el front también use textContent.
/// </summary>
public sealed class SinHtmlAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
            return ValidationResult.Success;

        if (ContieneCodigo(texto))
            return new ValidationResult(
                $"El campo {validationContext.DisplayName} contiene caracteres no permitidos.");

        return ValidationResult.Success;
    }

    internal static bool ContieneCodigo(string texto) =>
        texto.Contains('<') ||
        texto.Contains('>') ||
        texto.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
        Regex.IsMatch(texto, @"\bon[a-z]+\s*=", RegexOptions.IgnoreCase);
}
