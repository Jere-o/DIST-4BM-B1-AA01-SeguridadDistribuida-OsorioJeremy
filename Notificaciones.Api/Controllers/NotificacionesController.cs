using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Attributes;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Models;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[InternalApiKey]
public class NotificacionesController : ControllerBase
{
    private readonly NotificacionesDbContext _context;
    private readonly IServicioCorreo _servicioCorreo;
    private readonly ILogger<NotificacionesController> _logger;

    public NotificacionesController(
        NotificacionesDbContext context,
        IServicioCorreo servicioCorreo,
        ILogger<NotificacionesController> logger)
    {
        _context = context;
        _servicioCorreo = servicioCorreo;
        _logger = logger;
    }

    [HttpPost("bienvenida")]
    public async Task<IActionResult> EnviarBienvenida([FromBody] NotificacionBienvenidaDto dto)
    {
        var destinatario = dto.ObtenerDestinatario();
        if (string.IsNullOrWhiteSpace(destinatario))
        {
            return BadRequest(new { mensaje = "El destinatario o correo es requerido." });
        }

        var asunto = "Bienvenido a Sistema Comercial";
        var nombre = dto.ObtenerNombre();
        var cuerpoHtml = $"<h2>¡Bienvenido a Sistema Comercial!</h2><p>Estimado/a {nombre},</p><p>Su cuenta ha sido creada exitosamente en nuestra plataforma.</p><p>Atentamente,<br>Equipo de Sistema Comercial</p>";

        var (exito, error) = await _servicioCorreo.EnviarCorreoAsync(destinatario, asunto, cuerpoHtml);

        var envio = new EnvioCorreo
        {
            UsuarioId = dto.UsuarioId,
            Destinatario = destinatario,
            Asunto = asunto,
            Tipo = "Bienvenida",
            Estado = exito ? "Enviado" : "Fallido",
            DetalleError = exito ? null : Truncar(error, 500),
            FechaEnvio = DateTime.UtcNow
        };

        _context.EnviosCorreo.Add(envio);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            mensaje = exito ? "Notificación de bienvenida enviada." : "Registro de bienvenida creado con estado fallido.",
            idEnvio = envio.IdEnvio,
            estado = envio.Estado,
            detalleError = envio.DetalleError
        });
    }

    [HttpPost("recuperacion")]
    public async Task<IActionResult> EnviarRecuperacion([FromBody] NotificacionRecuperacionDto dto)
    {
        var destinatario = dto.ObtenerDestinatario();
        if (string.IsNullOrWhiteSpace(destinatario))
        {
            return BadRequest(new { mensaje = "El destinatario o correo es requerido." });
        }

        var enlace = dto.ObtenerEnlace();
        var nombre = dto.ObtenerNombre();

        // Privacidad estricta: NUNCA se guardan tokens, contraseñas ni enlaces en la base de datos ni en logs
        _logger.LogInformation("Procesando solicitud de correo de recuperación para el destinatario {Destinatario}", destinatario);

        var asunto = "Recuperación de Contraseña";
        var cuerpoHtml = $"<h2>Recuperación de Contraseña</h2>" +
                         $"<p>Estimado/a {nombre},</p>" +
                         $"<p>Hemos recibido una solicitud para restablecer su contraseña en Sistema Comercial.</p>" +
                         $"<p><a href=\"{enlace}\">Haga clic aquí para restablecer su contraseña</a></p>" +
                         $"<p>Si el enlace no funciona, copie y pegue la siguiente URL en su navegador: {enlace}</p>" +
                         $"<p>Si usted no solicitó este cambio, ignore este correo electrónico.</p>";

        var (exito, error) = await _servicioCorreo.EnviarCorreoAsync(destinatario, asunto, cuerpoHtml);

        var envio = new EnvioCorreo
        {
            UsuarioId = dto.UsuarioId,
            Destinatario = destinatario,
            Asunto = asunto,
            Tipo = "Recuperacion",
            Estado = exito ? "Enviado" : "Fallido",
            DetalleError = exito ? null : Truncar(error, 500),
            FechaEnvio = DateTime.UtcNow
        };

        // Guardamos el registro en dbo.EnviosCorreo sin tokens, enlaces ni contraseñas
        _context.EnviosCorreo.Add(envio);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            mensaje = exito ? "Correo de recuperación enviado exitosamente." : "Registro de recuperación creado con estado fallido.",
            idEnvio = envio.IdEnvio,
            estado = envio.Estado,
            detalleError = envio.DetalleError
        });
    }

    [HttpPost("aviso-perfil")]
    public async Task<IActionResult> EnviarAvisoPerfil([FromBody] NotificacionAvisoPerfilDto dto)
    {
        var destinatario = dto.ObtenerDestinatario();
        if (string.IsNullOrWhiteSpace(destinatario))
        {
            return BadRequest(new { mensaje = "El destinatario o correo es requerido." });
        }

        var asunto = "Aviso de Modificación de Perfil";
        var nombre = dto.ObtenerNombre();
        var detalleMensaje = string.IsNullOrWhiteSpace(dto.Mensaje) 
            ? "Le informamos que los datos de su perfil han sido actualizados en la plataforma." 
            : dto.Mensaje;

        var cuerpoHtml = $"<h2>Actualización de Perfil</h2><p>Estimado/a {nombre},</p><p>{detalleMensaje}</p><p>Si usted no realizó estos cambios, comuníquese con soporte de inmediato.</p>";

        var (exito, error) = await _servicioCorreo.EnviarCorreoAsync(destinatario, asunto, cuerpoHtml);

        var envio = new EnvioCorreo
        {
            UsuarioId = dto.UsuarioId,
            Destinatario = destinatario,
            Asunto = asunto,
            Tipo = "AvisoPerfil",
            Estado = exito ? "Enviado" : "Fallido",
            DetalleError = exito ? null : Truncar(error, 500),
            FechaEnvio = DateTime.UtcNow
        };

        _context.EnviosCorreo.Add(envio);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            mensaje = exito ? "Aviso de perfil enviado exitosamente." : "Registro de aviso de perfil creado con estado fallido.",
            idEnvio = envio.IdEnvio,
            estado = envio.Estado,
            detalleError = envio.DetalleError
        });
    }

    [HttpGet("historial")]
    public async Task<ActionResult<IEnumerable<EnvioCorreo>>> ObtenerHistorial([FromQuery] string? usuarioId = null)
    {
        var query = _context.EnviosCorreo.AsQueryable();

        if (!string.IsNullOrWhiteSpace(usuarioId))
        {
            query = query.Where(e => e.UsuarioId == usuarioId);
        }

        var historial = await query
            .OrderByDescending(e => e.FechaEnvio)
            .ToListAsync();

        return Ok(historial);
    }

    private static string? Truncar(string? texto, int longitudMaxima)
    {
        if (string.IsNullOrEmpty(texto)) return null;
        return texto.Length <= longitudMaxima ? texto : texto[..longitudMaxima];
    }
}
