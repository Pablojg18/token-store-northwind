using System.Security.Claims;
using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using APIWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Autenticación: registro de clientes, login con captcha local y bloqueo tras
/// 3 intentos, alta de personal solo para Admin y perfil mínimo.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly ContextoBD _db;
    private readonly ServicioToken _token;
    private readonly ServicioCaptcha _captcha;
    private readonly RelojCDMX _reloj;
    private readonly PasswordHasher<Usuario> _hasher = new();

    public AuthController(ContextoBD db, ServicioToken token, ServicioCaptcha captcha, RelojCDMX reloj)
    {
        _db = db;
        _token = token;
        _captcha = captcha;
        _reloj = reloj;
    }

    // GET: api/auth/captcha
    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult Captcha()
    {
        var (id, pregunta) = _captcha.Crear();
        return Ok(new { exito = true, captchaId = id, pregunta });
    }

    // POST: api/auth/registro
    [HttpPost("registro")]
    [AllowAnonymous]
    public async Task<IActionResult> Registro([FromBody] RegistroClienteDto dto)
    {
        if (!_captcha.Validar(dto.CaptchaId, dto.CaptchaRespuesta))
            return BadRequest(new
            {
                exito = false,
                mensaje = "Captcha incorrecto o caducado. Solicita otro.",
                errores = new[] { new { campo = "CaptchaRespuesta", mensaje = "Responde el captcha correctamente." } }
            });

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Usuarios.AnyAsync(u => u.Email == email))
            return Conflict(new
            {
                exito = false,
                mensaje = "Ya existe una cuenta con ese correo.",
                errores = new[] { new { campo = "Email", mensaje = "Ya existe una cuenta con ese correo." } }
            });

        await using var tx = await _db.Database.BeginTransactionAsync();

        var cliente = new Customer
        {
            CustomerId = await GenerarCustomerId(),
            CompanyName = dto.Empresa.Trim(),
            ContactName = dto.Contacto?.Trim(),
            Address = dto.Direccion?.Trim(),
            City = dto.Ciudad?.Trim(),
            Country = dto.Pais?.Trim(),
            Phone = dto.Telefono?.Trim(),
            Activo = true
        };

        var usuario = new Usuario
        {
            Email = email,
            Rol = "Cliente", // El rol NUNCA se toma del cuerpo de la petición.
            CustomerId = cliente.CustomerId,
            Activo = true,
            FechaCreacion = _reloj.AhoraLocal
        };
        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);

        // Se guarda primero el cliente: la FK de Usuarios apunta a Customers.
        _db.Customers.Add(cliente);
        await _db.SaveChangesAsync();
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return StatusCode(StatusCodes.Status201Created, new
        {
            exito = true,
            mensaje = "Cliente registrado correctamente.",
            email = usuario.Email,
            customerId = cliente.CustomerId
        });
    }

    // POST: api/auth/login
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        if (!_captcha.Validar(dto.CaptchaId, dto.CaptchaRespuesta))
            return BadRequest(new
            {
                exito = false,
                mensaje = "Captcha incorrecto o caducado. Solicita otro.",
                errores = new[] { new { campo = "CaptchaRespuesta", mensaje = "Responde el captcha correctamente." } }
            });

        var email = dto.Email.Trim().ToLowerInvariant();
        await using var tx = await _db.Database.BeginTransactionAsync();
        var usuario = await _db.Usuarios.FromSqlInterpolated(
            $"SELECT * FROM Usuarios WHERE Email = {email} FOR UPDATE").FirstOrDefaultAsync();

        // Mensaje genérico: no revelamos si el correo existe.
        if (usuario is null)
            return Unauthorized(new { exito = false, mensaje = "Correo o contraseña incorrectos." });


        if (usuario.BloqueadoHasta.HasValue)
        {
            if (usuario.BloqueadoHasta.Value > _reloj.AhoraLocal)
            {
                var minutosRestantes = Math.Max(1, (int)Math.Ceiling((usuario.BloqueadoHasta.Value - _reloj.AhoraLocal).TotalMinutes));
                return StatusCode(StatusCodes.Status423Locked, new
                {
                    exito = false,
                    mensaje = $"Cuenta bloqueada. Intenta de nuevo en {minutosRestantes} min."
                });
            }

            // El bloqueo ya venció: empezamos de cero para no re-bloquear con un solo fallo.
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHasta = null;
        }

        if (_hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, dto.Password)
            == PasswordVerificationResult.Failed)
        {
            usuario.IntentosFallidos++;
            var bloqueado = usuario.IntentosFallidos >= 3;
            if (bloqueado) usuario.BloqueadoHasta = _reloj.AhoraLocal.AddMinutes(15);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return bloqueado
                ? StatusCode(StatusCodes.Status423Locked, new
                {
                    exito = false,
                    mensaje = "Cuenta bloqueada. Intenta de nuevo en 15 min."
                })
                : Unauthorized(new
                {
                    exito = false,
                    // Mensaje idéntico al de correo inexistente: no filtramos si la cuenta existe.
                    mensaje = "Correo o contraseña incorrectos."
                });
        }

        // No revelar el estado de una cuenta sin comprobar antes la contraseña.
        if (!usuario.Activo)
            return StatusCode(StatusCodes.Status403Forbidden,
                new { exito = false, mensaje = "Tu cuenta está desactivada. Contacta al administrador." });

        if (!string.IsNullOrWhiteSpace(usuario.CustomerId))
        {
            var clienteActivo = await _db.Customers
                .Where(c => c.CustomerId == usuario.CustomerId)
                .Select(c => (bool?)c.Activo)
                .FirstOrDefaultAsync();

            if (clienteActivo != true)
            {
                usuario.Activo = false;
                await _db.SaveChangesAsync();
            await tx.CommitAsync();
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { exito = false, mensaje = "Tu cuenta está desactivada. Contacta al administrador." });
            }
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var (token, minutos) = _token.Crear(usuario);
        SeguridadSesion.GuardarCookie(Response, token, minutos);
        return Ok(new
        {
            exito = true,
            token,
            expiraEn = minutos,
            rol = usuario.Rol,
            nombre = await NombreDe(usuario)
        });
    }

    // POST: api/auth/registro-empleado  (solo Admin)
    [HttpPost("registro-empleado")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> RegistroEmpleado([FromBody] RegistroPersonalDto dto) =>
        AltaPersonal(dto, "Empleado");

    // POST: api/auth/registro-admin  (solo Admin)
    [HttpPost("registro-admin")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> RegistroAdmin([FromBody] RegistroPersonalDto dto) =>
        AltaPersonal(dto, "Admin");

    // GET: api/auth/perfil
    [HttpGet("perfil")]
    [Authorize]
    public async Task<IActionResult> Perfil()
    {
        var usuario = await UsuarioActual();
        return usuario is null
            ? Unauthorized(new { exito = false, mensaje = "Inicia sesión para continuar." })
            : Ok(await ConstruirPerfil(usuario));
    }

    // PUT: api/auth/perfil  — el rol y las claves foráneas nunca se tocan.
    [HttpPut("perfil")]
    [Authorize]
    public async Task<IActionResult> ActualizarPerfil([FromBody] PerfilActualizarDto dto)
    {
        var usuario = await UsuarioActual();
        if (usuario is null)
            return Unauthorized(new { exito = false, mensaje = "Inicia sesión para continuar." });

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Usuarios.AnyAsync(u => u.Email == email && u.Id != usuario.Id))
            return Conflict(new
            {
                exito = false,
                mensaje = "Ya existe una cuenta con ese correo.",
                errores = new[] { new { campo = "Email", mensaje = "Ya existe una cuenta con ese correo." } }
            });

        usuario.Email = email;

        if (!string.IsNullOrWhiteSpace(usuario.CustomerId))
        {
            var cliente = await _db.Customers.FindAsync(usuario.CustomerId);
            if (cliente is not null)
            {
                cliente.CompanyName = dto.Empresa?.Trim() ?? cliente.CompanyName;
                cliente.ContactName = dto.Contacto?.Trim();
                cliente.Address = dto.Direccion?.Trim();
                cliente.City = dto.Ciudad?.Trim();
                cliente.Country = dto.Pais?.Trim();
                cliente.Phone = dto.Telefono?.Trim();
            }
        }

        if (usuario.EmployeeId.HasValue)
        {
            var empleado = await _db.Employees.FindAsync(usuario.EmployeeId.Value);
            if (empleado is not null)
            {
                if (!string.IsNullOrWhiteSpace(dto.Nombre)) empleado.FirstName = dto.Nombre.Trim();
                if (!string.IsNullOrWhiteSpace(dto.Apellido)) empleado.LastName = dto.Apellido.Trim();
                empleado.Title = dto.Titulo?.Trim();
                empleado.HomePhone = dto.Telefono?.Trim();
            }
        }

        await _db.SaveChangesAsync();
        return Ok(new
        {
            exito = true,
            mensaje = "Perfil actualizado correctamente.",
            perfil = await ConstruirPerfil(usuario)
        });
    }

    // PUT: api/auth/empleados/{employeeId}/perfil — solo Admin edita a un Empleado/Otro Admin.
    // El id viene de la ruta (nunca del cuerpo) y el rol del objetivo se comprueba.
    [HttpPut("empleados/{employeeId:int}/perfil")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ActualizarPerfilEmpleado(int employeeId,
        [FromBody] PerfilEmpleadoAdminDto dto)
    {
        var objetivo = await _db.Usuarios.FirstOrDefaultAsync(
            u => u.EmployeeId == employeeId && u.Activo);
        if (objetivo is null || !objetivo.EmployeeId.HasValue ||
            objetivo.Rol is not ("Empleado" or "Admin"))
            return NotFound(new { exito = false, mensaje = "El empleado no existe." });

        var empleado = await _db.Employees.FindAsync(objetivo.EmployeeId.Value);
        if (empleado is null)
            return NotFound(new { exito = false, mensaje = "El empleado no existe." });

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Usuarios.AnyAsync(u => u.Email == email && u.Id != objetivo.Id))
            return Conflict(new
            {
                exito = false,
                mensaje = "Ya existe una cuenta con ese correo.",
                errores = new[] { new { campo = "Email", mensaje = "Ya existe una cuenta con ese correo." } }
            });

        objetivo.Email = email;
        if (!string.IsNullOrWhiteSpace(dto.Nombre)) empleado.FirstName = dto.Nombre.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Apellido)) empleado.LastName = dto.Apellido.Trim();
        empleado.Title = dto.Titulo?.Trim();
        empleado.HomePhone = dto.Telefono?.Trim();

        await _db.SaveChangesAsync();
        return Ok(new
        {
            exito = true,
            mensaje = "Perfil del tripulante actualizado correctamente.",
            perfil = await ConstruirPerfil(objetivo)
        });
    }

    // POST: api/auth/perfil/password  — cambio propio (requiere la clave actual).
    [HttpPost("perfil/password")]
    [Authorize]
    public async Task<IActionResult> CambiarPassword([FromBody] CambiarPasswordDto dto)
    {
        var usuario = await UsuarioActual();
        if (usuario is null)
            return Unauthorized(new { exito = false, mensaje = "Inicia sesión para continuar." });

        if (string.IsNullOrWhiteSpace(dto.PasswordActual) ||
            _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, dto.PasswordActual)
                == PasswordVerificationResult.Failed)
        {
            return BadRequest(new
            {
                exito = false,
                mensaje = "La contraseña actual no es correcta.",
                errores = new[] { new { campo = "PasswordActual", mensaje = "La contraseña actual no es correcta." } }
            });
        }

        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
        usuario.SecurityStamp = Guid.NewGuid().ToString("N");
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        await _db.SaveChangesAsync();

        SeguridadSesion.BorrarCookie(Response);
        return Ok(new { exito = true, mensaje = "Contraseña actualizada. Inicia sesión de nuevo." });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var usuario = await UsuarioActual();
        if (usuario is not null)
        {
            usuario.SecurityStamp = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync();
        }
        SeguridadSesion.BorrarCookie(Response);
        return Ok(new { exito = true, mensaje = "Sesiones cerradas correctamente." });
    }

    [HttpPatch("empleados/{employeeId:int}/password")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RestablecerPasswordEmpleado(int employeeId, [FromBody] CambiarPasswordDto dto)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.EmployeeId == employeeId);
        if (usuario is null) return NotFound(new { exito = false, mensaje = "El empleado no tiene cuenta asociada." });
        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
        usuario.SecurityStamp = Guid.NewGuid().ToString("N");
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        await _db.SaveChangesAsync();
        return Ok(new { exito = true, mensaje = "Contraseña restablecida. El empleado debe iniciar sesión de nuevo." });
    }

    private async Task<Usuario?> UsuarioActual()
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var id)) return null;
        return await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.Activo);
    }

    private async Task<PerfilDto> ConstruirPerfil(Usuario usuario)
    {
        var perfil = new PerfilDto
        {
            Id = usuario.Id,
            Email = usuario.Email,
            Rol = usuario.Rol,
            Nombre = await NombreDe(usuario),
            CustomerId = usuario.CustomerId,
            EmployeeId = usuario.EmployeeId
        };

        if (!string.IsNullOrWhiteSpace(usuario.CustomerId))
        {
            var c = await _db.Customers.AsNoTracking()
                .Where(x => x.CustomerId == usuario.CustomerId)
                .Select(x => new { x.CompanyName, x.ContactName, x.Address, x.City, x.Country, x.Phone })
                .FirstOrDefaultAsync();
            if (c is not null)
            {
                perfil.Empresa = c.CompanyName;
                perfil.Contacto = c.ContactName;
                perfil.Direccion = c.Address;
                perfil.Ciudad = c.City;
                perfil.Pais = c.Country;
                perfil.Telefono = c.Phone;
            }
        }

        if (usuario.EmployeeId.HasValue)
        {
            var e = await _db.Employees.AsNoTracking()
                .Where(x => x.EmployeeId == usuario.EmployeeId.Value)
                .Select(x => new { x.FirstName, x.LastName, x.Title, x.HomePhone })
                .FirstOrDefaultAsync();
            if (e is not null)
            {
                perfil.Nombre = e.FirstName + " " + e.LastName;
                perfil.NombreEmpleado = e.FirstName;
                perfil.ApellidoEmpleado = e.LastName;
                perfil.Titulo = e.Title;
                perfil.Telefono = e.HomePhone;
            }
        }

        return perfil;
    }

    private async Task<IActionResult> AltaPersonal(RegistroPersonalDto dto, string rol)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Usuarios.AnyAsync(u => u.Email == email))
            return Conflict(new
            {
                exito = false,
                mensaje = "Ya existe una cuenta con ese correo.",
                errores = new[] { new { campo = "Email", mensaje = "Ya existe una cuenta con ese correo." } }
            });

        await using var tx = await _db.Database.BeginTransactionAsync();

        var empleado = new Employee
        {
            FirstName = dto.Nombre.Trim(),
            LastName = dto.Apellido.Trim(),
            Title = dto.Titulo?.Trim(),
            HomePhone = dto.Telefono?.Trim(),
            HireDate = _reloj.AhoraLocal
        };

        var usuario = new Usuario
        {
            Email = email,
            Rol = rol, // Forzado por el servidor, no por el cliente.
            Activo = true,
            FechaCreacion = _reloj.AhoraLocal
        };
        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);

        _db.Employees.Add(empleado);
        await _db.SaveChangesAsync(); // Necesitamos el EmployeeID generado.

        usuario.EmployeeId = empleado.EmployeeId;
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return StatusCode(StatusCodes.Status201Created, new
        {
            exito = true,
            mensaje = rol == "Admin" ? "Administrador creado correctamente." : "Empleado creado correctamente.",
            email = usuario.Email,
            employeeId = empleado.EmployeeId
        });
    }

    private async Task<string> NombreDe(Usuario usuario)
    {
        if (usuario.EmployeeId.HasValue)
        {
            var emp = await _db.Employees.AsNoTracking()
                .Where(e => e.EmployeeId == usuario.EmployeeId.Value)
                .Select(e => e.FirstName + " " + e.LastName)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(emp)) return emp;
        }

        if (!string.IsNullOrWhiteSpace(usuario.CustomerId))
        {
            var nombre = await _db.Customers.AsNoTracking()
                .Where(c => c.CustomerId == usuario.CustomerId)
                .Select(c => c.ContactName ?? c.CompanyName)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(nombre)) return nombre;
        }

        return usuario.Email.Split('@')[0];
    }

    private async Task<string> GenerarCustomerId()
    {
        // 36^5 combinaciones; no limita a 90 clientes con el mismo prefijo.
        for (var intento = 0; intento < 20; intento++)
        {
            var candidato = System.Security.Cryptography.RandomNumberGenerator.GetString(
                "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", 5);
            if (!await _db.Customers.AnyAsync(c => c.CustomerId == candidato)) return candidato;
        }
        throw new ReglaNegocioException("No se pudo generar el identificador. Intenta registrarte de nuevo.", 409);
    }
}
