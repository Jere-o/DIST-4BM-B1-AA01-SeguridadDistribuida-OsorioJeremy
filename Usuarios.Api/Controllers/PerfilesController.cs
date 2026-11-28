using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Attributes;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Models;

namespace Usuarios.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PerfilesController : ControllerBase
{
    private readonly UsuariosDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PerfilesController> _logger;

    public PerfilesController(
        UsuariosDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<PerfilesController> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("interno")]
    [InternalApiKey]
    public async Task<IActionResult> CrearPerfilInterno([FromBody] CrearPerfilInternoDto dto)
    {
        var existe = await _context.PerfilesUsuario
            .AnyAsync(p => p.UsuarioId == dto.UsuarioId || p.Correo == dto.Correo);

        if (existe)
        {
            return Conflict(new { mensaje = "El perfil ya existe para el usuario o correo especificado." });
        }

        var perfil = new PerfilUsuario
        {
            UsuarioId = dto.UsuarioId,
            NombreCompleto = dto.NombreCompleto,
            Correo = dto.Correo,
            Telefono = dto.Telefono,
            Ciudad = dto.Ciudad,
            Direccion = dto.Direccion,
            FechaCreacion = DateTime.UtcNow,
            FechaActualizacion = null
        };

        _context.PerfilesUsuario.Add(perfil);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(ObtenerPerfilPorUsuarioId), new { usuarioId = perfil.UsuarioId }, perfil);
    }

    [HttpGet("mi-perfil")]
    [Authorize]
    public async Task<ActionResult<PerfilUsuario>> ObtenerMiPerfil()
    {
        var usuarioIdActual = ObtenerUsuarioIdActual();
        if (string.IsNullOrWhiteSpace(usuarioIdActual))
        {
            return Unauthorized(new { mensaje = "Identificador de usuario no encontrado en el token." });
        }

        var perfil = await _context.PerfilesUsuario
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioIdActual);

        if (perfil == null)
        {
            return NotFound(new { mensaje = "Perfil no encontrado." });
        }

        return Ok(perfil);
    }

    [HttpGet("{usuarioId}")]
    [Authorize]
    public async Task<ActionResult<PerfilUsuario>> ObtenerPerfilPorUsuarioId(string usuarioId)
    {
        var usuarioIdActual = ObtenerUsuarioIdActual();

        // Si el solicitante tiene rol Cliente y pide otro usuarioId, se rechaza con 403 Forbidden
        if (EsCliente() && !string.Equals(usuarioIdActual, usuarioId, StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                mensaje = "Acceso denegado: un cliente no tiene permisos para consultar perfiles de otros usuarios."
            });
        }

        // Si no es Administrador y tampoco es el propietario del perfil, se rechaza con 403
        if (!EsAdministrador() && !string.Equals(usuarioIdActual, usuarioId, StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                mensaje = "Acceso denegado: no cuenta con privilegios suficientes para consultar este perfil."
            });
        }

        var perfil = await _context.PerfilesUsuario
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);

        if (perfil == null)
        {
            return NotFound(new { mensaje = "Perfil no encontrado." });
        }

        return Ok(perfil);
    }

    [HttpPut("mi-perfil")]
    [Authorize]
    public async Task<IActionResult> ActualizarMiPerfil([FromBody] ActualizarPerfilDto dto)
    {
        var usuarioIdActual = ObtenerUsuarioIdActual();
        if (string.IsNullOrWhiteSpace(usuarioIdActual))
        {
            return Unauthorized(new { mensaje = "Identificador de usuario no encontrado en el token." });
        }

        var perfil = await _context.PerfilesUsuario
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioIdActual);

        if (perfil == null)
        {
            return NotFound(new { mensaje = "Perfil no encontrado para actualizar." });
        }

        // Edita exclusivamente NombreCompleto, Telefono, Ciudad, Direccion
        perfil.NombreCompleto = dto.NombreCompleto;
        perfil.Telefono = dto.Telefono;
        perfil.Ciudad = dto.Ciudad;
        perfil.Direccion = dto.Direccion;
        perfil.FechaActualizacion = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        // Notifica opcionalmente al servicio de Notificaciones sin fallar si este falla o no responde
        await NotificarCambioPerfilAsync(perfil);

        return Ok(perfil);
    }

    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IEnumerable<PerfilUsuario>>> ObtenerTodosLosPerfiles()
    {
        var perfiles = await _context.PerfilesUsuario
            .OrderByDescending(p => p.FechaCreacion)
            .ToListAsync();

        return Ok(perfiles);
    }

    private async Task NotificarCambioPerfilAsync(PerfilUsuario perfil)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("NotificacionesClient");
            var internalApiKey = _configuration["InternalApiKey"];

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/notificaciones/aviso-perfil");
            if (!string.IsNullOrWhiteSpace(internalApiKey))
            {
                request.Headers.Add("X-Internal-Api-Key", internalApiKey);
            }

            request.Content = JsonContent.Create(new
            {
                usuarioId = perfil.UsuarioId,
                destinatario = perfil.Correo,
                nombreCompleto = perfil.NombreCompleto,
                mensaje = "Los datos de su perfil han sido actualizados satisfactoriamente."
            });

            var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Notificaciones.Api respondió con código no exitoso: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            // La actualización de perfil nunca debe fallar si la notificación no puede ser enviada
            _logger.LogWarning(ex, "No se pudo enviar la notificación de aviso de perfil a Notificaciones.Api");
        }
    }

    private string? ObtenerUsuarioIdActual()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("uid")
            ?? User.FindFirstValue("id");
    }

    private bool EsAdministrador()
    {
        return User.IsInRole("Administrador");
    }

    private bool EsCliente()
    {
        return User.IsInRole("Cliente");
    }
}
