namespace APIWeb.Servicios;

/// <summary>
/// Error de regla de negocio. El middleware global lo convierte en una respuesta
/// uniforme con el código HTTP indicado (409 por defecto).
/// </summary>
public sealed class ReglaNegocioException : Exception
{
    public int StatusCode { get; }

    public ReglaNegocioException(string mensaje, int statusCode = StatusCodes.Status409Conflict)
        : base(mensaje) => StatusCode = statusCode;
}
