using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs;

public class RegistroDto
{
    [Required(ErrorMessage = "El nombre completo es requerido.")]
    [MaxLength(150)]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo electrónico es requerido.")]
    [EmailAddress(ErrorMessage = "El formato de correo no es válido.")]
    [MaxLength(150)]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida.")]
    [MinLength(6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la contraseña.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = string.Empty;

    [MaxLength(25)]
    public string? Telefono { get; set; }

    [MaxLength(100)]
    public string? Ciudad { get; set; }

    [MaxLength(250)]
    public string? Direccion { get; set; }
}

public class LoginDto
{
    [Required(ErrorMessage = "El correo es requerido.")]
    [EmailAddress]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida.")]
    public string Password { get; set; } = string.Empty;
}

public class GoogleLoginDto
{
    [Required(ErrorMessage = "El idToken de Google es requerido.")]
    public string IdToken { get; set; } = string.Empty;
}

public class RecuperarPasswordDto
{
    [Required(ErrorMessage = "El correo es requerido.")]
    [EmailAddress]
    public string Correo { get; set; } = string.Empty;
}

public class RestablecerPasswordDto
{
    [Required(ErrorMessage = "El correo es requerido.")]
    [EmailAddress]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El token de recuperación es requerido.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es requerida.")]
    [MinLength(6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    public string NuevaPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la nueva contraseña.")]
    [Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class CambiarPasswordDto
{
    [Required(ErrorMessage = "La contraseña actual es requerida.")]
    public string PasswordActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es requerida.")]
    [MinLength(6, ErrorMessage = "La nueva contraseña debe tener al menos 6 caracteres.")]
    public string NuevaPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la nueva contraseña.")]
    [Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class CambiarRolDto
{
    [Required(ErrorMessage = "El nuevo rol es requerido.")]
    public string Rol { get; set; } = string.Empty;
}

public class CambiarEstadoDto
{
    [Required]
    public bool EstaActivo { get; set; }
}
