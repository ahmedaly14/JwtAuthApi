namespace JwtAuthApi.Services;

/// <summary>User info extracted from a verified Google ID token.</summary>
public record GoogleUserInfo(string Email, string FullName, string GoogleId);

/// <summary>Contract for Google OAuth token verification.</summary>
public interface IGoogleAuthService
{
    /// <summary>
    /// Verifies a Google ID token and returns the user information embedded in it.
    /// Throws <see cref="Exception"/> if the token is invalid.
    /// </summary>
    Task<GoogleUserInfo> VerifyGoogleTokenAsync(string idToken);
}
