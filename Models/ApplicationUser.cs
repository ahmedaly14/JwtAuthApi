using Microsoft.AspNetCore.Identity;

namespace JwtAuthApi.Models;

/// <summary>Extended Identity user with application-specific fields.</summary>
public class ApplicationUser : IdentityUser
{
    /// <summary>Full display name of the user.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>UTC date/time when the account was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Hashed refresh token stored in the database.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>UTC expiry date/time for the refresh token.</summary>
    public DateTime? RefreshTokenExpiry { get; set; }
}
