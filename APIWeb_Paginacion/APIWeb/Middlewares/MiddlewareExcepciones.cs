using APIWeb.Servicios;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace APIWeb.Middlewares;

/// <summary>
/// Captura cualquier excepción para no devolver stack traces ni datos internos.
/// Las reglas de negocio se convierten en 409/400 con un mensaje claro.
/// </summary>
public sealed class MiddlewareExcepciones
{
    private readonly RequestDelegate _siguiente;
    private readonly ILogger<MiddlewareExcepciones> _logger;

    public MiddlewareExcepciones(RequestDelegate siguiente, ILogger<MiddlewareExcepciones> logger)
    {
        _siguiente = siguiente;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        try
        {
            await _siguiente(contexto);
        }
        catch (ReglaNegocioException ex)
        {
            await Responder(contexto, ex.StatusCode, ex.Message);
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is MySqlException { Number: 1062 })
        {
            await Responder(contexto, 409, "Ya existe un registro con esos datos. Revisa los campos únicos.");
        }
        catch (Exception ex) when (ex.GetBaseException() is MySqlException { Number: 1213 or 1205 })
        {
            await Responder(contexto, 409, "Los datos cambiaron durante la operación. Actualiza e intenta de nuevo.");
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is MySqlException { Number: 1451 or 1452 })
        {
            await Responder(contexto, 409, "No se puede completar la operación porque hay registros relacionados.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error no controlado al procesar {Metodo} {Ruta}",
                contexto.Request.Method, contexto.Request.Path);
            await Responder(contexto, StatusCodes.Status500InternalServerError,
                "Ocurrió un error. Intenta más tarde.");
        }
    }

    private static Task Responder(HttpContext contexto, int codigo, string mensaje)
    {
        if (contexto.Response.HasStarted) return Task.CompletedTask;
        contexto.Response.Clear();
        contexto.Response.StatusCode = codigo;
        return contexto.Response.WriteAsJsonAsync(new { exito = false, mensaje });
    }
}

public static class ExtensionMiddlewareExcepciones
{
    public static IApplicationBuilder UseMiddlewareExcepciones(this IApplicationBuilder app) =>
        app.UseMiddleware<MiddlewareExcepciones>();
}
