using APIWeb.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace APIWeb.Controllers;

/// <summary>
/// Listado mínimo de empleados. El alta se hace en api/auth/registro-empleado
/// y api/auth/registro-admin (solo Admin).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class EmpleadosController : ControllerBase
{
    private readonly ContextoBD _db;

    public EmpleadosController(ContextoBD db) => _db = db;

    // GET: api/empleados
    [HttpGet]
    [Authorize(Roles = "Empleado,Admin")]
    public async Task<IActionResult> Listar() => Ok(await _db.Employees.AsNoTracking()
        .OrderBy(e => e.LastName)
        .Select(e => new
        {
            e.EmployeeId,
            Nombre = e.FirstName + " " + e.LastName,
            NombreEmpleado = e.FirstName,
            ApellidoEmpleado = e.LastName,
            e.Title,
            e.HomePhone,
            Email = _db.Usuarios.Where(u => u.EmployeeId == e.EmployeeId)
                .Select(u => u.Email).FirstOrDefault(),
            Rol = _db.Usuarios.Where(u => u.EmployeeId == e.EmployeeId)
                .Select(u => u.Rol).FirstOrDefault()
        })
        .ToListAsync());
}
