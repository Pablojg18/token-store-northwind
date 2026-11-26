using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using System.Text.RegularExpressions;
using APIWeb.Data;
using APIWeb.DTOs;
using APIWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Servicios;

// Comandos locales de mantenimiento; no existen endpoints públicos equivalentes.
public static class ComandosAdministracion
{
    public static async Task EjecutarAsync(string[] args, IConfiguration config)
    {
        var cadena = config.GetConnectionString("ConexionMySQL")
            ?? throw new InvalidOperationException("Configura ConnectionStrings__ConexionMySQL.");
        await using var db = new ContextoBD(new DbContextOptionsBuilder<ContextoBD>().UseMySQL(cadena).Options);
        if (args.Contains("--inicializar-bd"))
        {
            // El administrador de MySQL crea la BD previamente. Nunca la borramos.
            await db.Database.OpenConnectionAsync();
            var conexion = db.Database.GetDbConnection();
            foreach (var sentencia in db.Database.GenerateCreateScript().Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var sql = sentencia.Trim();
                if (sql.StartsWith("CREATE TABLE ", StringComparison.OrdinalIgnoreCase))
                    await Ejecutar(conexion, sql.Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS "));
                else if (Regex.IsMatch(sql, @"^CREATE (UNIQUE )?INDEX", RegexOptions.IgnoreCase))
                {
                    var match = Regex.Match(sql, @"INDEX `([^`]+)` ON `([^`]+)`", RegexOptions.IgnoreCase);
                    if (match.Success && !await ExisteIndice(conexion, match.Groups[2].Value, match.Groups[1].Value))
                        await Ejecutar(conexion, sql);
                }
            }
            await AgregarColumna(conexion, "customers", "Activo", "TINYINT(1) NOT NULL DEFAULT 1");
            await AgregarColumna(conexion, "products", "ImageUrl", "VARCHAR(500) NULL");
            await AgregarColumna(conexion, "suppliers", "HomePage", "VARCHAR(500) NULL");
            await AgregarColumna(conexion, "Usuarios", "SecurityStamp", "VARCHAR(32) NOT NULL DEFAULT ''");
            await Ejecutar(conexion, "UPDATE Usuarios SET SecurityStamp = REPLACE(UUID(), '-', '') WHERE SecurityStamp = ''");
            foreach (var (tabla, campo, indice) in new[] {
                ("products", "ProductName", "UX_products_nombre"),
                ("suppliers", "CompanyName", "UX_suppliers_nombre"),
                ("categories", "CategoryName", "UX_categories_nombre") })
            {
                if (await Escalar(conexion, $"SELECT COUNT(*) FROM (SELECT `{campo}` FROM `{tabla}` GROUP BY `{campo}` HAVING COUNT(*) > 1) duplicados") > 0)
                    throw new InvalidOperationException($"Hay nombres duplicados en {tabla}. Corrígelos antes de inicializar; no se eliminaron registros.");
                // En bases anteriores el índice con el nombre original puede no ser único.
                if (!await ExisteIndice(conexion, tabla, indice))
                    await Ejecutar(conexion, $"CREATE UNIQUE INDEX `{indice}` ON `{tabla}` (`{campo}`)");
            }
            Console.WriteLine("Esquema completo y controles de seguridad inicializados. No se borraron datos.");
        }
        if (args.Contains("--crear-admin"))
        {
            var dto = new RegistroPersonalDto {
                Email = config["Bootstrap:Email"] ?? "", Password = config["Bootstrap:Password"] ?? "",
                Nombre = config["Bootstrap:Nombre"] ?? "", Apellido = config["Bootstrap:Apellido"] ?? ""
            };
            Validator.ValidateObject(dto, new ValidationContext(dto), true);
            await db.Database.OpenConnectionAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            // Bloquea las altas iniciales concurrentes en esta base.
            var conexion = db.Database.GetDbConnection();
            if (await Escalar(conexion, "SELECT GET_LOCK(CONCAT(DATABASE(), ':bootstrap'), 10)") != 1)
                throw new InvalidOperationException("No se pudo bloquear el aprovisionamiento inicial.");
            try
            {
                if (await db.Usuarios.AnyAsync(u => u.Rol == "Admin" && u.Activo && u.EmployeeId != null))
                    throw new InvalidOperationException("Ya existe un administrador con empleado asociado. Usa el panel para dar de alta al resto.");
                var email = dto.Email.Trim().ToLowerInvariant();
                var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == email);
                if (usuario is not null && usuario.Rol != "Admin")
                    throw new InvalidOperationException("El correo ya corresponde a un cliente/empleado. Usa un correo nuevo para el administrador inicial.");
                var empleado = new Employee { FirstName = dto.Nombre.Trim(), LastName = dto.Apellido.Trim(),
                    Title = "Administrador", HireDate = DateTime.Now };
                db.Employees.Add(empleado);
                await db.SaveChangesAsync();
                usuario ??= new Usuario { Email = email, FechaCreacion = DateTime.Now };
                if (usuario.Id == 0) db.Usuarios.Add(usuario);
                usuario.Rol = "Admin"; usuario.EmployeeId = empleado.EmployeeId; usuario.CustomerId = null;
                usuario.Activo = true; usuario.IntentosFallidos = 0; usuario.BloqueadoHasta = null;
                usuario.SecurityStamp = Guid.NewGuid().ToString("N");
                usuario.PasswordHash = new PasswordHasher<Usuario>().HashPassword(usuario, dto.Password);
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                Console.WriteLine("Administrador inicial creado con su empleado asociado.");
            }
            finally { await Escalar(conexion, "SELECT RELEASE_LOCK(CONCAT(DATABASE(), ':bootstrap'))"); }
        }
        if (args.Contains("--datos-demo"))
        {
            if (!await db.Products.AnyAsync())
            {
                var categoria = await db.Categories.FirstOrDefaultAsync() ?? new Category { CategoryName = "Demostración" };
                if (categoria.CategoryId == 0) db.Categories.Add(categoria);
                await db.SaveChangesAsync();
                db.Products.AddRange(
                    new Product { ProductName = "Café de demostración", CategoryId = categoria.CategoryId, UnitPrice = 80, UnitsInStock = 30, Discontinued = false },
                    new Product { ProductName = "Té de demostración", CategoryId = categoria.CategoryId, UnitPrice = 50, UnitsInStock = 20, Discontinued = false },
                    new Product { ProductName = "Producto retirado de demostración", CategoryId = categoria.CategoryId, UnitPrice = 25, UnitsInStock = 5, Discontinued = true });
                await db.SaveChangesAsync();
            }
            Console.WriteLine("Catálogo de demostración disponible (sin usuarios ni contraseñas de prueba).");
        }
    }

    private static async Task Ejecutar(DbConnection conexion, string sql)
    {
        await using var cmd = conexion.CreateCommand(); cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
    private static async Task<long> Escalar(DbConnection conexion, string sql)
    {
        await using var cmd = conexion.CreateCommand(); cmd.CommandText = sql;
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }
    private static Task<bool> ExisteIndice(DbConnection conexion, string tabla, string indice) =>
        Existe(conexion, "STATISTICS", "INDEX_NAME", tabla, indice);
    private static async Task<bool> Existe(DbConnection conexion, string catalogo, string campo, string tabla, string nombre)
    {
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM information_schema.{catalogo} WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tabla AND {campo} = @nombre";
        var p = cmd.CreateParameter(); p.ParameterName = "@tabla"; p.Value = tabla; cmd.Parameters.Add(p);
        p = cmd.CreateParameter(); p.ParameterName = "@nombre"; p.Value = nombre; cmd.Parameters.Add(p);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    }
    private static async Task AgregarColumna(DbConnection conexion, string tabla, string campo, string definicion)
    {
        if (!await Existe(conexion, "COLUMNS", "COLUMN_NAME", tabla, campo))
            await Ejecutar(conexion, $"ALTER TABLE `{tabla}` ADD COLUMN `{campo}` {definicion}");
    }
}
