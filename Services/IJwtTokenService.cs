using System.Security.Claims;
using JwtAuthApi.Models;

namespace JwtAuthApi.Services;

/// <summary>Contract for JWT access token and refresh token operations.</summary>
public interface IJwtTokenService
{
    /// <summary>Generates a signed JWT access token for the given user and roles.</summary>
    (string Token, DateTime Expiration) GenerateAccessToken(ApplicationUser user, IList<string> roles);

    /// <summary>Generates a cryptographically secure refresh token.</summary>
    string GenerateRefreshToken();

    /// <summary>
    /// Extracts the ClaimsPrincipal from an expired (or valid) JWT without validating its lifetime.
    /// Used during token refresh to read identity from the old access token.
    /// </summary>
    ClaimsPrincipal GetPrincipalFromExpiredToken(string token);
}
