using System.Globalization;

namespace APIWeb.Servicios;

/// <summary>
/// Reloj de negocio: las fechas que se guardan en MySQL usan hora local de CDMX
/// (America/Mexico_City). Los instantes de autenticación (JWT y captcha) siguen
/// en UTC porque las librerías de tokens esperan ese valor.
/// </summary>
public sealed class RelojCDMX
{
    public static readonly TimeZoneInfo Zona =
        TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>Hora actual de CDMX con Kind=Unspecified, lista para columnas DATETIME.</summary>
    public DateTime AhoraLocal => DateTime.SpecifyKind(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zona), DateTimeKind.Unspecified);

    /// <summary>Texto listo para mostrar en el ticket, en hora de CDMX.</summary>
    public string Formatear(DateTime? valor)
    {
        if (!valor.HasValue) return "—";

        var fecha = valor.Value.Kind == DateTimeKind.Utc
            ? TimeZoneInfo.ConvertTimeFromUtc(valor.Value, Zona)
            : DateTime.SpecifyKind(valor.Value, DateTimeKind.Unspecified);

        return fecha.ToString("dd/MM/yyyy HH:mm", Cultura);
    }
}
