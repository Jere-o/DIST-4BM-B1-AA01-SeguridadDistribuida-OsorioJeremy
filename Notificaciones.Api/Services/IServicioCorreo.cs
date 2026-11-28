namespace Notificaciones.Api.Services;

public class SmtpSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromName { get; set; } = "Sistema Comercial";
}

public interface IServicioCorreo
{
    Task<(bool Exito, string? Error)> EnviarCorreoAsync(string destinatario, string asunto, string cuerpoHtml);
}
