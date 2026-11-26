using System.Text;
using System.Threading.RateLimiting;
using APIWeb.Data;
using APIWeb.Middlewares;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

if (args.Contains("--inicializar-bd") || args.Contains("--crear-admin") || args.Contains("--datos-demo"))
{
    await ComandosAdministracion.EjecutarAsync(args, builder.Configuration);
    return;
}

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    // Solo se confía en el proxy de la misma VM (loopback, valor predeterminado).
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opciones.ForwardLimit = 1;
});

// Base de datos Northwind (MySQL).
builder.Services.AddDbContext<ContextoBD>(options =>
    options.UseMySQL(builder.Configuration.GetConnectionString("ConexionMySQL")
        ?? throw new InvalidOperationException("Falta la cadena de conexión 'ConnectionStrings:ConexionMySQL'.")));

builder.Services.AddSingleton<ServicioToken>();
builder.Services.AddSingleton<ServicioCaptcha>();
builder.Services.AddSingleton<RelojCDMX>();

builder.Services.AddControllers();
builder.WebHost.ConfigureKestrel(opciones => opciones.Limits.MaxRequestBodySize = 64 * 1024);
builder.Services.AddHttpsRedirection(opciones =>
{
    opciones.HttpsPort = builder.Environment.IsDevelopment()
        ? builder.Configuration.GetValue("Https:Port", 7214) : 443;
    opciones.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
});

// Respuestas de validación uniformes: { exito, mensaje, errores: [{ campo, mensaje }] }.
// Se configura después de AddControllers para que no lo sobrescriba su valor por defecto.
// El campo permite al front señalar exactamente qué input falló.
builder.Services.Configure<ApiBehaviorOptions>(opciones =>
{
    opciones.InvalidModelStateResponseFactory = contexto =>
    {
        var errores = contexto.ModelState
            .Where(entrada => entrada.Value?.Errors.Count > 0)
            .Select(entrada => new
            {
                campo = entrada.Key,
                mensaje = string.Join(" ", entrada.Value!.Errors
                    .Select(e => e.ErrorMessage)
                    .Where(m => !string.IsNullOrWhiteSpace(m)))
            })
            .Where(e => !string.IsNullOrWhiteSpace(e.mensaje))
            .ToList();

        var primero = errores.FirstOrDefault()?.mensaje ?? "Datos inválidos.";
        return new BadRequestObjectResult(new
        {
            exito = false,
            mensaje = "Revisa los campos marcados.",
            primerError = primero,
            errores
        });
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddOpenApi();

// CORS: en producción no se abre a orígenes externos; el front se sirve desde la API.
// Solo Development puede ampliarlo para herramientas locales.
var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>()
    ?? (builder.Environment.IsDevelopment()
        ? new[] { "https://localhost:7214" }
        : Array.Empty<string>());
builder.Services.AddCors(opciones =>
{
    opciones.AddDefaultPolicy(politica => politica
        .WithOrigins(origenes)
        .AllowAnyMethod()
        .AllowAnyHeader());
});

// JWT HS256 con validación de emisor, audiencia, firma y expiración.
// La clave NO vive en appsettings.json: en producción se exige Jwt__Key (>= 32 bytes).
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException(
        "Configura Jwt__Key con al menos 32 bytes antes de publicar (variable de entorno o secreto).");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opciones =>
    {
        opciones.MapInboundClaims = false; // Usamos los nombres de claim cortos que emitimos.
        opciones.Events = new JwtBearerEvents
        {
            OnMessageReceived = contexto =>
            {
                // La cookie permite navegar a HTML protegido. Las mutaciones de API
                // siguen exigiendo Authorization: Bearer y no aceptan cookies (CSRF).
                if ((HttpMethods.IsGet(contexto.Request.Method) || HttpMethods.IsHead(contexto.Request.Method)) &&
                    SeguridadSesion.Paginas.ContainsKey(contexto.Request.Path.Value ?? ""))
                    contexto.Token = contexto.Request.Cookies[SeguridadSesion.CookiePagina];
                return Task.CompletedTask;
            },
            OnTokenValidated = SeguridadSesion.ValidarToken,
            OnChallenge = async contexto =>
            {
                contexto.HandleResponse();
                contexto.Response.StatusCode = 401;
                contexto.Response.Headers.WWWAuthenticate = "Bearer";
                await contexto.Response.WriteAsJsonAsync(new { exito = false, mensaje = "Tu sesión terminó o no es válida. Inicia sesión para continuar." });
            },
            OnForbidden = async contexto =>
            {
                contexto.Response.StatusCode = 403;
                await contexto.Response.WriteAsJsonAsync(new { exito = false, mensaje = "No tienes permiso para realizar esta acción." });
            }
        };
        opciones.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", p => p.RequireRole("Admin"))
    .AddPolicy("Personal", p => p.RequireRole("Empleado", "Admin"))
    .AddPolicy("Cliente", p => p.RequireRole("Cliente"));

// HSTS: el navegador recordará HTTPS durante un año en producción.
builder.Services.AddHsts(opciones =>
{
    opciones.MaxAge = TimeSpan.FromDays(365);
    opciones.IncludeSubDomains = true;
    opciones.Preload = false; // Actívalo solo cuando el dominio esté listo para la lista pública.
});

// Límite de peticiones en auth para frenar fuerza bruta.
builder.Services.AddRateLimiter(opciones =>
{
    opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opciones.OnRejected = async (contexto, cancelacion) =>
    {
        contexto.HttpContext.Response.Headers.RetryAfter = "60";
        await contexto.HttpContext.Response.WriteAsJsonAsync(new { exito = false,
            mensaje = "Demasiadas solicitudes. Espera un minuto e intenta de nuevo." }, cancelacion);
    };
    opciones.AddPolicy("auth", contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

app.UseForwardedHeaders();

app.UseMiddlewareExcepciones();

// Cabeceras de seguridad (también para archivos estáticos).
// Los JS/CSS/fonts se sirven desde wwwroot/vendor: no hay CDN en la CSP.
app.Use(async (contexto, siguiente) =>
{
    contexto.Response.OnStarting(() =>
    {
        contexto.Response.Headers["X-Frame-Options"] = "DENY";
        contexto.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "script-src 'self'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: https:; font-src 'self' data:; " +
            "connect-src 'self'; form-action 'self'; frame-ancestors 'none'; " +
            "base-uri 'self'; object-src 'none'";
        contexto.Response.Headers["X-Content-Type-Options"] = "nosniff";
        contexto.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        contexto.Response.Headers["Permissions-Policy"] =
            "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        contexto.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
        contexto.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        var ruta = contexto.Request.Path.Value ?? "";
        if (ruta.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            ruta.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) || ruta == "/" ||
            ruta.StartsWith("/css/", StringComparison.OrdinalIgnoreCase) ||
            ruta.StartsWith("/js/", StringComparison.OrdinalIgnoreCase) ||
            ruta.StartsWith("/vendor/", StringComparison.OrdinalIgnoreCase))
            contexto.Response.Headers["Cache-Control"] = "no-store";
        return Task.CompletedTask;
    });
    await siguiente();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Token Store API");
        c.RoutePrefix = "swagger";
    });
}

// HTTPS siempre. HSTS solo en producción (en local no queremos cachear el puerto 7214).
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (contexto, siguiente) =>
{
    if (SeguridadSesion.Paginas.TryGetValue(contexto.Request.Path.Value ?? "", out var roles))
    {
        if (contexto.User.Identity?.IsAuthenticated != true)
        {
            SeguridadSesion.BorrarCookie(contexto.Response);
            contexto.Response.Redirect("/login.html");
            return;
        }
        if (!roles.Any(contexto.User.IsInRole))
        {
            contexto.Response.StatusCode = 403;
            contexto.Response.ContentType = "text/html; charset=utf-8";
            await contexto.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "acceso-denegado.html"));
            return;
        }
    }
    await siguiente();
});

// Cliente estático: la portada es la tienda; la gestión sigue en index.html.
app.UseDefaultFiles(new DefaultFilesOptions
{
    DefaultFileNames = new List<string> { "home.html", "index.html" }
});
app.UseStaticFiles();

app.MapControllers();
app.MapGet("/api/salud", () => Results.Ok(new { exito = true, mensaje = "Servicio disponible." }));

app.Run();

public partial class Program { }
