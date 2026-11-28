using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Services;

public static class DataSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, IConfiguration configuration, ILogger logger)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Asegurar la existencia de los roles Cliente y Administrador
        string[] roles = ["Cliente", "Administrador"];
        foreach (var rol in roles)
        {
            if (!await roleManager.RoleExistsAsync(rol))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(rol));
                if (roleResult.Succeeded)
                {
                    logger.LogInformation("Rol '{Rol}' creado exitosamente.", rol);
                }
            }
        }

        // Crear usuario administrador inicial si SeedAdmin:Email y SeedAdmin:Password no están vacíos
        var adminEmail = configuration["SeedAdmin:Email"];
        var adminPassword = configuration["SeedAdmin:Password"];

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    NombreCompleto = "Administrador del Sistema",
                    EstaActivo = true,
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(adminUser, adminPassword);
                if (createResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Administrador");
                    logger.LogInformation("Usuario Administrador inicial ({Email}) creado con éxito.", adminEmail);
                }
                else
                {
                    logger.LogWarning("No se pudo crear el usuario Administrador inicial: {Errores}",
                        string.Join(", ", createResult.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
