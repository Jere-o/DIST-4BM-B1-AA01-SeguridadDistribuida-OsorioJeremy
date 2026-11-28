using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.DTOs;

public class NotificacionBienvenidaDto
{
    public string? UsuarioId { get; set; }

    [EmailAddress]
    public string? Destinatario { get; set; }

    [EmailAddress]
    public string? Correo { get; set; }

    public string? Nombre { get; set; }

    public string? NombreCompleto { get; set; }

    public string ObtenerDestinatario() =>
        !string.IsNullOrWhiteSpace(Correo) ? Correo : (Destinatario ?? string.Empty);

    public string ObtenerNombre() =>
        !string.IsNullOrWhiteSpace(Nombre) ? Nombre : (!string.IsNullOrWhiteSpace(NombreCompleto) ? NombreCompleto : "Usuario");
}

public class NotificacionRecuperacionDto
{
    public string? UsuarioId { get; set; }

    [EmailAddress]
    public string? Destinatario { get; set; }

    [EmailAddress]
    public string? Correo { get; set; }

    public string? Nombre { get; set; }

    public string? TokenOEnlace { get; set; }

    public string? Enlace { get; set; }

    public string ObtenerDestinatario() =>
        !string.IsNullOrWhiteSpace(Correo) ? Correo : (Destinatario ?? string.Empty);

    public string ObtenerEnlace() =>
        !string.IsNullOrWhiteSpace(Enlace) ? Enlace : (TokenOEnlace ?? string.Empty);

    public string ObtenerNombre() =>
        !string.IsNullOrWhiteSpace(Nombre) ? Nombre : "Usuario";
}

public class NotificacionAvisoPerfilDto
{
    public string? UsuarioId { get; set; }

    [EmailAddress]
    public string? Destinatario { get; set; }

    [EmailAddress]
    public string? Correo { get; set; }

    public string? Nombre { get; set; }

    public string? NombreCompleto { get; set; }

    public string? Mensaje { get; set; }

    public string ObtenerDestinatario() =>
        !string.IsNullOrWhiteSpace(Correo) ? Correo : (Destinatario ?? string.Empty);

    public string ObtenerNombre() =>
        !string.IsNullOrWhiteSpace(NombreCompleto) ? NombreCompleto : (!string.IsNullOrWhiteSpace(Nombre) ? Nombre : "Usuario");
}
