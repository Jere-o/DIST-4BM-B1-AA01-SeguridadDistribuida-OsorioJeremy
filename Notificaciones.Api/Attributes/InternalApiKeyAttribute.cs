using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Notificaciones.Api.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class InternalApiKeyAttribute : Attribute, IAsyncAuthorizationFilter
{
    private const string ApiKeyHeaderName = "X-Internal-Api-Key";

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expectedApiKey = configuration["InternalApiKey"];

        if (string.IsNullOrWhiteSpace(expectedApiKey))
        {
            context.Result = new UnauthorizedObjectResult(new
            {
                mensaje = "Acceso no autorizado: InternalApiKey no está configurada en el servidor."
            });
            return Task.CompletedTask;
        }

        if (!context.HttpContext.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey) ||
            !string.Equals(expectedApiKey, extractedApiKey.ToString(), StringComparison.Ordinal))
        {
            context.Result = new UnauthorizedObjectResult(new
            {
                mensaje = "Acceso no autorizado: API Key interna ausente o inválida."
            });
            return Task.CompletedTask;
        }

        return Task.CompletedTask;
    }
}
