using System.Collections.Concurrent;

namespace APIWeb.Servicios;

/// <summary>
/// Captcha local: la API genera una suma simple y guarda la respuesta en memoria
/// durante 3 minutos. No depende de servicios externos y se valida en el servidor.
/// Limitación documentada: al reiniciar la API se pierden los desafíos pendientes.
/// </summary>
public sealed class ServicioCaptcha
{
    private sealed class Desafio
    {
        public int Respuesta { get; init; }
        public DateTime Expira { get; init; }
    }

    private readonly ConcurrentDictionary<string, Desafio> _desafios = new();
    private static readonly Random Aleatorio = new();

    public (string Id, string Pregunta) Crear()
    {
        Limpiar();

        int a, b;
        lock (Aleatorio)
        {
            a = Aleatorio.Next(2, 10);
            b = Aleatorio.Next(2, 10);
        }

        var id = Guid.NewGuid().ToString("N");
        _desafios[id] = new Desafio
        {
            Respuesta = a + b,
            Expira = DateTime.UtcNow.AddMinutes(3)
        };

        return (id, $"¿Cuánto es {a} + {b}?");
    }

    public bool Validar(string? id, string? respuesta)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(respuesta))
            return false;

        // Se consume aunque sea incorrecto: así no se puede adivinar repetidamente.
        if (!_desafios.TryRemove(id, out var desafio) || desafio.Expira < DateTime.UtcNow)
            return false;

        return int.TryParse(respuesta.Trim(), out var valor) && valor == desafio.Respuesta;
    }

    private void Limpiar()
    {
        var ahora = DateTime.UtcNow;
        foreach (var par in _desafios)
            if (par.Value.Expira < ahora)
                _desafios.TryRemove(par.Key, out _);
    }
}
