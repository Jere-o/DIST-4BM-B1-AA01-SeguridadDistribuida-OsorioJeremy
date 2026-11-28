using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Usuarios.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Base de datos UsuariosDB
builder.Services.AddDbContext<UsuariosDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("UsuariosConnection")));

// Configuración de JWT Bearer
var jwtSection = builder.Configuration.GetSection("Jwt");
var configuredKey = jwtSection["Key"];
// Para arranque seguro antes de cargar secretos mediante user-secrets
var keyBytes = !string.IsNullOrWhiteSpace(configuredKey)
    ? Encoding.UTF8.GetBytes(configuredKey)
    : Encoding.UTF8.GetBytes("ClaveSecretaTemporalParaArranqueSeguroSinSecretosCargadosAun1234567890!");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
        ValidateIssuer = true,
        ValidIssuer = jwtSection["Issuer"] ?? "Auth.Api",
        ValidateAudience = true,
        ValidAudience = jwtSection["Audience"] ?? "SistemaComercial",
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

// IHttpClientFactory con cliente "NotificacionesClient"
var notificacionesUrl = builder.Configuration["ServiceUrls:NotificacionesApi"] ?? "https://localhost:7003";
builder.Services.AddHttpClient("NotificacionesClient", client =>
{
    client.BaseAddress = new Uri(notificacionesUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
});

// Swagger con soporte para Bearer e InternalApiKey
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Usuarios.Api",
        Version = "v1",
        Description = "Microservicio de Perfiles de Usuario"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Autenticación JWT usando el esquema Bearer. Ingrese 'Bearer' [espacio] y luego su token.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    c.AddSecurityDefinition("InternalApiKey", new OpenApiSecurityScheme
    {
        Description = "Header de autenticación interna: X-Internal-Api-Key",
        Name = "X-Internal-Api-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "InternalApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapControllers();

app.Run();
