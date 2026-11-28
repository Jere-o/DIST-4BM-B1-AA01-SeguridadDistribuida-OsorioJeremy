using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(150)]
    public string NombreCompleto { get; set; } = string.Empty;

    public bool EstaActivo { get; set; } = true;

    [MaxLength(256)]
    public string? GoogleSub { get; set; }
}
