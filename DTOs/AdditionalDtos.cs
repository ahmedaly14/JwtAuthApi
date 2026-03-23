using System.ComponentModel.DataAnnotations;

namespace JwtAuthApi.DTOs;

/// <summary>Payload for token refresh.</summary>
public class RefreshTokenDto
{
    [Required] public string AccessToken { get; set; } = string.Empty;
    [Required] public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>Payload for forgot-password request.</summary>
public class ForgotPasswordDto
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Payload to reset a password using a token.</summary>
public class ResetPasswordDto
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required] public string Token { get; set; } = string.Empty;
    [Required, MinLength(8)] public string NewPassword { get; set; } = string.Empty;
}

/// <summary>Payload for Google Sign-In.</summary>
public class GoogleAuthDto
{
    [Required] public string IdToken { get; set; } = string.Empty;
}

/// <summary>Payload to resend email confirmation.</summary>
public class ResendConfirmationDto
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Data returned by GET /api/auth/me.</summary>
public class UserInfoDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public IList<string> Roles { get; set; } = new List<string>();
    public DateTime CreatedAt { get; set; }
    public bool EmailConfirmed { get; set; }
}
