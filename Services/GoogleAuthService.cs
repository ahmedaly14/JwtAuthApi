using Google.Apis.Auth;
using JwtAuthApi.Configurations;
using Microsoft.Extensions.Options;

namespace JwtAuthApi.Services;

/// <inheritdoc />
public class GoogleAuthService : IGoogleAuthService
{
    private readonly GoogleAuthSettings _settings;
    private readonly ILogger<GoogleAuthService> _logger;

    public GoogleAuthService(IOptions<GoogleAuthSettings> googleOptions, ILogger<GoogleAuthService> logger)
    {
        _settings = googleOptions.Value;
        _logger   = logger;
    }

    /// <inheritdoc />
    public async Task<GoogleUserInfo> VerifyGoogleTokenAsync(string idToken)
    {
        try
        {
            var validationSettings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = new[] { _settings.ClientId }
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, validationSettings);

            _logger.LogInformation("Google token verified for subject {GoogleId}.", payload.Subject);

            return new GoogleUserInfo(
                Email:    payload.Email,
                FullName: payload.Name ?? payload.Email,
                GoogleId: payload.Subject
            );
        }
        catch (InvalidJwtException ex)
        {
            _logger.LogWarning(ex, "Google ID token validation failed.");
            throw new UnauthorizedAccessException("Invalid Google ID token.", ex);
        }
    }
}
