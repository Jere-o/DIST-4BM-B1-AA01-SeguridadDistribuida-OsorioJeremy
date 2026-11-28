using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrador")]
public class AdminController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        UserManager<ApplicationUser> userManager,
        ILogger<AdminController> logger)
    {
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet("usuarios")]
    public async Task<IActionResult> ListarUsuarios()
    {
        var usuarios = await _userManager.Users.ToListAsync();
        var resultado = new List<object>();

        foreach (var u in usuarios)
        {
            var roles = await _userManager.GetRolesAsync(u);
            resultado.Add(new
            {
                id = u.Id,
                correo = u.Email,
                nombreCompleto = u.NombreCompleto,
                estaActivo = u.EstaActivo,
                roles
            });
        }

        return Ok(resultado);
    }

    [HttpPut("usuarios/{id}/rol")]
    public async Task<IActionResult> CambiarRol(string id, [FromBody] CambiarRolDto dto)
    {
        if (dto.Rol != "Cliente" && dto.Rol != "Administrador")
        {
            return BadRequest(new { mensaje = "Rol inválido. Los roles permitidos son 'Cliente' o 'Administrador'." });
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound(new { mensaje = "Usuario no encontrado." });
        }

        var currentRoles = await _userManager.GetRolesAsync(user);

        // Si se intenta quitar el rol de Administrador
        if (currentRoles.Contains("Administrador") && dto.Rol != "Administrador")
        {
            var admins = await _userManager.GetUsersInRoleAsync("Administrador");
            var activeAdmins = admins.Where(a => a.EstaActivo).ToList();

            if (user.EstaActivo && activeAdmins.Count <= 1 && activeAdmins.Any(a => a.Id == user.Id))
            {
                return BadRequest(new
                {
                    mensaje = "Operación denegada: no se puede remover el rol de Administrador al último administrador activo del sistema."
                });
            }
        }

        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, dto.Rol);

        _logger.LogInformation("Rol de usuario {Email} cambiado a {Rol}", user.Email, dto.Rol);

        return Ok(new
        {
            mensaje = $"Rol de usuario actualizado a '{dto.Rol}' con éxito.",
            usuarioId = user.Id,
            nuevoRol = dto.Rol
        });
    }

    [HttpPut("usuarios/{id}/estado")]
    public async Task<IActionResult> CambiarEstado(string id, [FromBody] CambiarEstadoDto dto)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound(new { mensaje = "Usuario no encontrado." });
        }

        // Si se intenta desactivar a un administrador, validar que no sea el último activo
        if (!dto.EstaActivo && await _userManager.IsInRoleAsync(user, "Administrador"))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Administrador");
            var activeAdmins = admins.Where(a => a.EstaActivo).ToList();

            if (activeAdmins.Count <= 1 && activeAdmins.Any(a => a.Id == user.Id))
            {
                return BadRequest(new
                {
                    mensaje = "Operación denegada: no se puede desactivar al último administrador activo del sistema."
                });
            }
        }

        user.EstaActivo = dto.EstaActivo;
        var updateResult = await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            return BadRequest(new
            {
                mensaje = "Error al actualizar el estado del usuario.",
                errores = updateResult.Errors.Select(e => e.Description)
            });
        }

        _logger.LogInformation("Estado de usuario {Email} cambiado a EstaActivo={Estado}", user.Email, dto.EstaActivo);

        return Ok(new
        {
            mensaje = $"Estado de usuario actualizado a {(dto.EstaActivo ? "Activo" : "Inactivo")} con éxito.",
            usuarioId = user.Id,
            estaActivo = user.EstaActivo
        });
    }
}
