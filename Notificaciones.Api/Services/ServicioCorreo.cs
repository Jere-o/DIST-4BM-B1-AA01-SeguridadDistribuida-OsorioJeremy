using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Notificaciones.Api.Services;

public class ServicioCorreo : IServicioCorreo
{
    private readonly SmtpSettings _smtpSettings;
    private readonly ILogger<ServicioCorreo> _logger;

    public ServicioCorreo(IOptions<SmtpSettings> smtpSettings, ILogger<ServicioCorreo> logger)
    {
        _smtpSettings = smtpSettings.Value;
        _logger = logger;
    }

    public async Task<(bool Exito, string? Error)> EnviarCorreoAsync(string destinatario, string asunto, string cuerpoHtml)
    {
        try
        {
            var message = new MimeMessage();
            var fromEmail = !string.IsNullOrWhiteSpace(_smtpSettings.User) ? _smtpSettings.User : "noreply@sistemacomercial.com";
            message.From.Add(new MailboxAddress(_smtpSettings.FromName, fromEmail));
            message.To.Add(MailboxAddress.Parse(destinatario));
            message.Subject = asunto;

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = cuerpoHtml
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();

            // Envío real con MailKit usando STARTTLS en el puerto configurado (ej. 587)
            await client.ConnectAsync(_smtpSettings.Host, _smtpSettings.Port, SecureSocketOptions.StartTls);

            if (!string.IsNullOrWhiteSpace(_smtpSettings.User) && !string.IsNullOrWhiteSpace(_smtpSettings.Password))
            {
                await client.AuthenticateAsync(_smtpSettings.User, _smtpSettings.Password);
            }

            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            _logger.LogInformation("Correo enviado satisfactoriamente a {Destinatario}", destinatario);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError("Error al enviar correo a {Destinatario}: {Mensaje}", destinatario, ex.Message);
            return (false, ex.Message);
        }
    }
}
