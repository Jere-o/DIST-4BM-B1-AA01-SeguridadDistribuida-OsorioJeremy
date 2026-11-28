using System.Security.Claims;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        IJwtService jwtService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _jwtService = jwtService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("registro")]
    public async Task<IActionResult> Registro([FromBody] RegistroDto dto)
    {
        // 1. Validar correo único
        var existente = await _userManager.FindByEmailAsync(dto.Correo);
        if (existente != null)
        {
            return Conflict(new { mensaje = "El correo electrónico ya se encuentra registrado." });
        }

        // 2. Crear usuario local con rol Cliente
        var user = new ApplicationUser
        {
            UserName = dto.Correo,
            Email = dto.Correo,
            NombreCompleto = dto.NombreCompleto,
            EstaActivo = true,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(user, dto.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new
            {
                mensaje = "Error al crear la cuenta de usuario.",
                errores = createResult.Errors.Select(e => e.Description)
            });
        }

        await _userManager.AddToRoleAsync(user, "Cliente");

        // 3. Crear perfil en Usuarios.Api (con patrón de compensación si falla o da timeout)
        bool perfilCreado = false;
        try
        {
            var usuariosClient = _httpClientFactory.CreateClient("UsuariosClient");
            using var perfilReq = new HttpRequestMessage(HttpMethod.Post, "/api/perfiles/interno");
            var internalApiKey = _configuration["InternalApiKey"];
            if (!string.IsNullOrWhiteSpace(internalApiKey))
            {
                perfilReq.Headers.Add("X-Internal-Api-Key", internalApiKey);
            }

            perfilReq.Content = JsonContent.Create(new
            {
                usuarioId = user.Id,
                nombreCompleto = dto.NombreCompleto,
                correo = dto.Correo,
                telefono = dto.Telefono,
                ciudad = dto.Ciudad,
                direccion = dto.Direccion
            });

            var perfilResp = await usuariosClient.SendAsync(perfilReq);
            if (perfilResp.IsSuccessStatusCode)
            {
                perfilCreado = true;
            }
            else
            {
                _logger.LogError("Fallo al crear perfil en Usuarios.Api. Código HTTP: {StatusCode}", perfilResp.StatusCode);
            }
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Timeout al comunicarse con Usuarios.Api. Ejecutando compensación (eliminando usuario en AuthDB).");
            await _userManager.DeleteAsync(user);
            return StatusCode(StatusCodes.Status408RequestTimeout, new
            {
                mensaje = "El servicio de perfiles tardó demasiado en responder. El registro ha sido revertido."
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Error de red al conectar con Usuarios.Api. Ejecutando compensación (eliminando usuario en AuthDB).");
            await _userManager.DeleteAsync(user);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                mensaje = "El servicio de usuarios no se encuentra disponible. El registro ha sido revertido."
            });
        }

        // Si la respuesta HTTP no fue exitosa, revertir usuario
        if (!perfilCreado)
        {
            _logger.LogError("Usuarios.Api rechazó la creación de perfil. Ejecutando compensación (eliminando usuario en AuthDB).");
            await _userManager.DeleteAsync(user);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                mensaje = "No fue posible crear el perfil en el servicio de usuarios. El registro ha sido revertido."
            });
        }

        // 4. Notificar a Notificaciones.Api (POST /api/notificaciones/bienvenida con X-Internal-Api-Key)
        // Si notificaciones falla, registrar en logs sin revertir la transacción principal
        try
        {
            var notifClient = _httpClientFactory.CreateClient("NotificacionesClient");
            using var notifReq = new HttpRequestMessage(HttpMethod.Post, "/api/notificaciones/bienvenida");
            var internalApiKey = _configuration["InternalApiKey"];
            if (!string.IsNullOrWhiteSpace(internalApiKey))
            {
                notifReq.Headers.Add("X-Internal-Api-Key", internalApiKey);
            }

            notifReq.Content = JsonContent.Create(new
            {
                usuarioId = user.Id,
                destinatario = user.Email,
                nombre = user.NombreCompleto
            });

            var notifResp = await notifClient.SendAsync(notifReq);
            if (!notifResp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Notificaciones.Api respondió con código no exitoso al enviar bienvenida: {StatusCode}", notifResp.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Excepción al intentar notificar bienvenida a Notificaciones.Api. El registro permanece activo.");
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            mensaje = "Usuario registrado exitosamente.",
            usuarioId = user.Id,
            correo = user.Email
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Correo);
        if (user == null)
        {
            return Unauthorized(new { mensaje = "Credenciales inválidas." });
        }

        // Verificar si la cuenta está activa
        if (!user.EstaActivo)
        {
            return Unauthorized(new { mensaje = "Credenciales inválidas o cuenta inactiva." });
        }

        // Verificar bloqueo por intentos fallidos
        if (await _userManager.IsLockedOutAsync(user))
        {
            return Unauthorized(new { mensaje = "La cuenta se encuentra temporalmente bloqueada por múltiples intentos fallidos. Intente nuevamente en 5 minutos." });
        }

        // Verificar contraseña
        var passwordValida = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!passwordValida)
        {
            await _userManager.AccessFailedAsync(user);
            return Unauthorized(new { mensaje = "Credenciales inválidas." });
        }

        // Reiniciar contador de fallos
        await _userManager.ResetAccessFailedCountAsync(user);

        // Obtener roles y generar JWT
        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiracion) = _jwtService.GenerarToken(user, roles);

        return Ok(new
        {
            token,
            expiracion,
            usuario = new
            {
                id = user.Id,
                correo = user.Email,
                nombreCompleto = user.NombreCompleto,
                roles
            }
        });
    }

    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginDto dto)
    {
        GoogleJsonWebSignature.Payload payload;
        try
        {
            var googleClientId = _configuration["GoogleAuth:ClientId"];
            var validationSettings = new GoogleJsonWebSignature.ValidationSettings();
            if (!string.IsNullOrWhiteSpace(googleClientId))
            {
                validationSettings.Audience = new[] { googleClientId };
            }

            payload = await GoogleJsonWebSignature.ValidateAsync(dto.IdToken, validationSettings);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Validación de token de Google rechazada.");
            return Unauthorized(new { mensaje = "Token de Google inválido o expirado." });
        }

        if (payload == null || !payload.EmailVerified)
        {
            return Unauthorized(new { mensaje = "Token de Google no válido o correo no verificado." });
        }

        // Buscar usuario por GoogleSub
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.GoogleSub == payload.Subject);

        if (user == null)
        {
            // Buscar por correo si ya existía localmente para asociar
            user = await _userManager.FindByEmailAsync(payload.Email);
            if (user != null)
            {
                user.GoogleSub = payload.Subject;
                await _userManager.UpdateAsync(user);
            }
            else
            {
                // Crear usuario nuevo con rol Cliente (nunca Administrador)
                user = new ApplicationUser
                {
                    UserName = payload.Email,
                    Email = payload.Email,
                    NombreCompleto = payload.Name ?? payload.Email,
                    GoogleSub = payload.Subject,
                    EstaActivo = true,
                    EmailConfirmed = true
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    return BadRequest(new
                    {
                        mensaje = "Error al aprovisionar la cuenta federada de Google.",
                        errores = createResult.Errors.Select(e => e.Description)
                    });
                }

                await _userManager.AddToRoleAsync(user, "Cliente");

                // Crear perfil en Usuarios.Api
                try
                {
                    var usuariosClient = _httpClientFactory.CreateClient("UsuariosClient");
                    using var perfilReq = new HttpRequestMessage(HttpMethod.Post, "/api/perfiles/interno");
                    var internalApiKey = _configuration["InternalApiKey"];
                    if (!string.IsNullOrWhiteSpace(internalApiKey))
                    {
                        perfilReq.Headers.Add("X-Internal-Api-Key", internalApiKey);
                    }

                    perfilReq.Content = JsonContent.Create(new
                    {
                        usuarioId = user.Id,
                        nombreCompleto = user.NombreCompleto,
                        correo = user.Email
                    });

                    await usuariosClient.SendAsync(perfilReq);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error al crear perfil en Usuarios.Api para usuario federado de Google");
                }
            }
        }

        if (!user.EstaActivo)
        {
            return Unauthorized(new { mensaje = "La cuenta se encuentra inactiva o deshabilitada." });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiracion) = _jwtService.GenerarToken(user, roles);

        return Ok(new
        {
            token,
            expiracion,
            usuario = new
            {
                id = user.Id,
                correo = user.Email,
                nombreCompleto = user.NombreCompleto,
                roles
            }
        });
    }

    [HttpPost("recuperar-password")]
    public async Task<IActionResult> RecuperarPassword([FromBody] RecuperarPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Correo);

        // Si el usuario existe y está activo, generar token y notificar
        if (user != null && user.EstaActivo)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            var frontendUrl = _configuration["FrontendResetUrl"] ?? "https://localhost:7001/reset.html";
            var encodedEmail = Uri.EscapeDataString(user.Email ?? string.Empty);
            var encodedToken = Uri.EscapeDataString(token);
            var enlaceRecuperacion = $"{frontendUrl}?email={encodedEmail}&token={encodedToken}";

            try
            {
                var notifClient = _httpClientFactory.CreateClient("NotificacionesClient");
                using var notifReq = new HttpRequestMessage(HttpMethod.Post, "/api/notificaciones/recuperacion");
                var internalApiKey = _configuration["InternalApiKey"];
                if (!string.IsNullOrWhiteSpace(internalApiKey))
                {
                    notifReq.Headers.Add("X-Internal-Api-Key", internalApiKey);
                }

                // Se envía el enlace armado al servicio de notificaciones
                // Importante: No se registran tokens en logs de Auth.Api
                notifReq.Content = JsonContent.Create(new
                {
                    usuarioId = user.Id,
                    destinatario = user.Email,
                    tokenOEnlace = enlaceRecuperacion
                });

                var notifResp = await notifClient.SendAsync(notifReq);
                if (!notifResp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Notificaciones.Api respondió {StatusCode} al solicitar recuperación", notifResp.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Excepción al enviar solicitud de recuperación a Notificaciones.Api");
            }
        }

        // Siempre responde 200 OK genérico sin revelar la existencia del correo ni exponer tokens
        return Ok(new
        {
            mensaje = "Si el correo electrónico se encuentra registrado en nuestro sistema, recibirá un enlace para restablecer su contraseña."
        });
    }

    [HttpPost("restablecer-password")]
    public async Task<IActionResult> RestablecerPassword([FromBody] RestablecerPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Correo);
        if (user == null)
        {
            return BadRequest(new { mensaje = "Solicitud inválida o token no válido." });
        }

        var resetResult = await _userManager.ResetPasswordAsync(user, dto.Token, dto.NuevaPassword);
        if (!resetResult.Succeeded)
        {
            return BadRequest(new
            {
                mensaje = "El token de recuperación es inválido, ha expirado o ya fue utilizado.",
                errores = resetResult.Errors.Select(e => e.Description)
            });
        }

        // Restablecer contador de accesos fallidos y desbloqueo si existiera
        await _userManager.ResetAccessFailedCountAsync(user);

        return Ok(new { mensaje = "Contraseña restablecida exitosamente. Ahora puede iniciar sesión con su nueva clave." });
    }

    [HttpPost("cambiar-password")]
    [Authorize]
    public async Task<IActionResult> CambiarPassword([FromBody] CambiarPasswordDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return Unauthorized();
        }

        var changeResult = await _userManager.ChangePasswordAsync(user, dto.PasswordActual, dto.NuevaPassword);
        if (!changeResult.Succeeded)
        {
            return BadRequest(new
            {
                mensaje = "La contraseña actual es incorrecta o la nueva contraseña no cumple los requisitos de seguridad.",
                errores = changeResult.Errors.Select(e => e.Description)
            });
        }

        return Ok(new { mensaje = "Contraseña modificada exitosamente." });
    }

    [HttpGet("google-config")]
    public IActionResult ObtenerGoogleConfig()
    {
        var clientId = _configuration["GoogleAuth:ClientId"] ?? string.Empty;
        return Ok(new { clientId });
    }
}
