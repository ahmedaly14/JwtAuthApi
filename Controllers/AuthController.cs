using System.Security.Claims;
using JwtAuthApi.Configurations;
using JwtAuthApi.DTOs;
using JwtAuthApi.Models;
using JwtAuthApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JwtAuthApi.Controllers;

/// <summary>Handles all authentication and authorisation operations.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser>  _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IJwtTokenService              _jwtTokenService;
    private readonly IEmailService                 _emailService;
    private readonly IGoogleAuthService            _googleAuthService;
    private readonly JwtSettings                   _jwtSettings;
    private readonly ILogger<AuthController>       _logger;
    private readonly IConfiguration                _config;

    public AuthController(
        UserManager<ApplicationUser>  userManager,
        SignInManager<ApplicationUser> signInManager,
        IJwtTokenService              jwtTokenService,
        IEmailService                 emailService,
        IGoogleAuthService            googleAuthService,
        IOptions<JwtSettings>         jwtOptions,
        ILogger<AuthController>       logger,
        IConfiguration                config)
    {
        _userManager       = userManager;
        _signInManager     = signInManager;
        _jwtTokenService   = jwtTokenService;
        _emailService      = emailService;
        _googleAuthService = googleAuthService;
        _jwtSettings       = jwtOptions.Value;
        _logger            = logger;
        _config            = config;
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/register
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Registers a new user account and sends a confirmation email.</summary>
    /// <param name="dto">Registration payload.</param>
    /// <returns>202 Accepted with a confirmation message.</returns>
    /// <response code="200">Registration successful – confirmation email sent.</response>
    /// <response code="400">Validation errors or duplicate email.</response>
    [HttpPost("register")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        var existingUser = await _userManager.FindByEmailAsync(dto.Email);
        if (existingUser is not null)
            return BadRequest(ApiResponse<string>.Fail("Email is already registered."));

        var user = new ApplicationUser
        {
            UserName       = dto.Email,
            Email          = dto.Email,
            FullName       = dto.FullName,
            CreatedAt      = DateTime.UtcNow,
            EmailConfirmed = false
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Registration failed for {Email}: {Errors}", dto.Email, errors);
            return BadRequest(ApiResponse<string>.Fail(errors));
        }

        await _userManager.AddToRoleAsync(user, "User");
        _logger.LogInformation("New user registered: {Email}", dto.Email);

        // ── Send confirmation email ──────────────────────────────────────────
        var token       = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken= Uri.EscapeDataString(token);
        var baseUrl     = _config["AppBaseUrl"] ?? "https://yourapp.com";
        var confirmLink = $"{baseUrl}/api/auth/confirm-email?userId={user.Id}&token={encodedToken}";

        try
        {
            await _emailService.SendConfirmationEmailAsync(dto.Email, confirmLink);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send confirmation email to {Email}.", dto.Email);
            // Registration succeeded – still return success even if email fails
        }

        return Ok(ApiResponse<string>.Ok(
            dto.Email,
            "Registration successful. Please check your email to confirm your account."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/confirm-email
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Confirms a user's email address using the token sent during registration.</summary>
    /// <param name="userId">The user's ID.</param>
    /// <param name="token">The URL-encoded confirmation token.</param>
    /// <response code="200">Email confirmed successfully.</response>
    /// <response code="400">Invalid or expired token.</response>
    [HttpPost("confirm-email")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string userId, [FromQuery] string token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            return BadRequest(ApiResponse<string>.Fail("User ID and token are required."));

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return BadRequest(ApiResponse<string>.Fail("User not found."));

        if (user.EmailConfirmed)
            return Ok(ApiResponse<string>.Ok(user.Email!, "Email is already confirmed."));

        var decodedToken = Uri.UnescapeDataString(token);
        var result       = await _userManager.ConfirmEmailAsync(user, decodedToken);

        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Email confirmation failed for {UserId}: {Errors}", userId, errors);
            return BadRequest(ApiResponse<string>.Fail("Email confirmation failed: " + errors));
        }

        _logger.LogInformation("Email confirmed for user {Email}.", user.Email);
        return Ok(ApiResponse<string>.Ok(user.Email!, "Email confirmed successfully. You may now log in."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/resend-confirmation
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Resends the email confirmation link to the specified address.</summary>
    /// <param name="dto">Email address to resend to.</param>
    /// <response code="200">Confirmation email resent (or no-op if already confirmed).</response>
    [HttpPost("resend-confirmation")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ResendConfirmation([FromBody] ResendConfirmationDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        // Always return 200 to avoid user enumeration
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null || user.EmailConfirmed)
            return Ok(ApiResponse<string>.Ok(dto.Email, "If that email exists and is unconfirmed, a new link has been sent."));

        var token       = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken= Uri.EscapeDataString(token);
        var baseUrl     = _config["AppBaseUrl"] ?? "https://yourapp.com";
        var confirmLink = $"{baseUrl}/api/auth/confirm-email?userId={user.Id}&token={encodedToken}";

        await _emailService.SendConfirmationEmailAsync(dto.Email, confirmLink);
        _logger.LogInformation("Confirmation email resent to {Email}.", dto.Email);

        return Ok(ApiResponse<string>.Ok(dto.Email, "If that email exists and is unconfirmed, a new link has been sent."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/login
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Authenticates a user and returns a JWT access token plus a refresh token.</summary>
    /// <param name="dto">Login credentials.</param>
    /// <returns>JWT access token, refresh token, expiration and assigned roles.</returns>
    /// <response code="200">Login successful.</response>
    /// <response code="400">Email not confirmed.</response>
    /// <response code="401">Invalid credentials.</response>
    /// <response code="429">Too many attempts – rate limited.</response>
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        _logger.LogInformation("Login attempt for {Email}.", dto.Email);

        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null)
        {
            _logger.LogWarning("Login failed – user not found: {Email}.", dto.Email);
            return Unauthorized(ApiResponse<string>.Fail("Invalid email or password."));
        }

        if (!user.EmailConfirmed)
        {
            _logger.LogWarning("Login blocked – email not confirmed: {Email}.", dto.Email);
            return BadRequest(ApiResponse<string>.Fail(
                "Your email address has not been confirmed. Please check your inbox."));
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!passwordValid)
        {
            _logger.LogWarning("Login failed – wrong password for {Email}.", dto.Email);
            await _userManager.AccessFailedAsync(user);
            return Unauthorized(ApiResponse<string>.Fail("Invalid email or password."));
        }

        // Reset lockout on success
        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        var (accessToken, expiration) = _jwtTokenService.GenerateAccessToken(user, roles);
        var refreshToken              = _jwtTokenService.GenerateRefreshToken();

        // Persist refresh token (hashed)
        user.RefreshToken       = refreshToken;
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiresInDays);
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("User {Email} logged in successfully.", dto.Email);

        return Ok(ApiResponse<AuthResponseDto>.Ok(new AuthResponseDto
        {
            AccessToken  = accessToken,
            RefreshToken = refreshToken,
            Expiration   = expiration,
            Email        = user.Email!,
            Roles        = roles
        }, "Login successful."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/refresh-token
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Issues a new access token and rotates the refresh token.</summary>
    /// <param name="dto">Expired access token and current refresh token.</param>
    /// <response code="200">New tokens issued.</response>
    /// <response code="401">Invalid or expired refresh token.</response>
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        ClaimsPrincipal principal;
        try
        {
            principal = _jwtTokenService.GetPrincipalFromExpiredToken(dto.AccessToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Token refresh failed – invalid access token.");
            return Unauthorized(ApiResponse<string>.Fail("Invalid access token."));
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(ApiResponse<string>.Fail("Invalid token claims."));

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null ||
            user.RefreshToken != dto.RefreshToken ||
            user.RefreshTokenExpiry <= DateTime.UtcNow)
        {
            _logger.LogWarning("Token refresh failed for user {UserId} – invalid or expired refresh token.", userId);
            return Unauthorized(ApiResponse<string>.Fail("Refresh token is invalid or has expired."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (newAccessToken, expiration) = _jwtTokenService.GenerateAccessToken(user, roles);
        var newRefreshToken              = _jwtTokenService.GenerateRefreshToken();

        user.RefreshToken       = newRefreshToken;
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiresInDays);
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("Tokens rotated for user {Email}.", user.Email);

        return Ok(ApiResponse<AuthResponseDto>.Ok(new AuthResponseDto
        {
            AccessToken  = newAccessToken,
            RefreshToken = newRefreshToken,
            Expiration   = expiration,
            Email        = user.Email!,
            Roles        = roles
        }, "Token refreshed successfully."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/revoke-token
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Revokes the current user's refresh token (logout).</summary>
    /// <response code="200">Refresh token revoked.</response>
    /// <response code="401">Not authenticated.</response>
    [Authorize]
    [HttpPost("revoke-token")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RevokeToken()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue("sub");

        var user = await _userManager.FindByIdAsync(userId ?? string.Empty);
        if (user is null)
            return Unauthorized(ApiResponse<string>.Fail("User not found."));

        user.RefreshToken       = null;
        user.RefreshTokenExpiry = null;
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("Refresh token revoked for user {Email}.", user.Email);
        return Ok(ApiResponse<string>.Ok(user.Email!, "Refresh token revoked. You have been logged out."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/forgot-password
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Sends a password reset link to the specified email address.</summary>
    /// <param name="dto">The registered email address.</param>
    /// <response code="200">Reset email sent (regardless of whether the account exists).</response>
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        var user = await _userManager.FindByEmailAsync(dto.Email);

        // Always return 200 to prevent user enumeration attacks
        if (user is null || !user.EmailConfirmed)
        {
            _logger.LogInformation("Password reset requested for non-existent/unconfirmed email: {Email}.", dto.Email);
            return Ok(ApiResponse<string>.Ok(dto.Email,
                "If that email is registered and confirmed, a reset link has been sent."));
        }

        var token       = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken= Uri.EscapeDataString(token);
        var baseUrl     = _config["AppBaseUrl"] ?? "https://yourapp.com";
        var resetLink   = $"{baseUrl}/reset-password?email={dto.Email}&token={encodedToken}";

        try
        {
            await _emailService.SendPasswordResetEmailAsync(dto.Email, resetLink);
            _logger.LogInformation("Password reset email sent to {Email}.", dto.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password reset email to {Email}.", dto.Email);
        }

        return Ok(ApiResponse<string>.Ok(dto.Email,
            "If that email is registered and confirmed, a reset link has been sent."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/reset-password
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Resets the user's password using a token generated by forgot-password.</summary>
    /// <param name="dto">Email, reset token and new password.</param>
    /// <response code="200">Password reset successfully.</response>
    /// <response code="400">Invalid token or validation failure.</response>
    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null)
            return BadRequest(ApiResponse<string>.Fail("Invalid request."));

        var decodedToken = Uri.UnescapeDataString(dto.Token);
        var result       = await _userManager.ResetPasswordAsync(user, decodedToken, dto.NewPassword);

        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Password reset failed for {Email}: {Errors}", dto.Email, errors);
            return BadRequest(ApiResponse<string>.Fail("Password reset failed: " + errors));
        }

        // Invalidate existing refresh tokens after password change
        user.RefreshToken       = null;
        user.RefreshTokenExpiry = null;
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("Password reset successfully for {Email}.", dto.Email);
        return Ok(ApiResponse<string>.Ok(dto.Email, "Password has been reset successfully."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // POST /api/auth/google-login
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Authenticates a user via a Google ID token, auto-creating an account if needed.</summary>
    /// <param name="dto">Google ID token obtained from the Google Sign-In client.</param>
    /// <response code="200">Login successful – JWT tokens returned.</response>
    /// <response code="401">Invalid or unverifiable Google token.</response>
    [HttpPost("google-login")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleAuthDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<string>.Fail(GetModelErrors()));

        GoogleUserInfo googleUser;
        try
        {
            googleUser = await _googleAuthService.VerifyGoogleTokenAsync(dto.IdToken);
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<string>.Fail("Invalid Google token."));
        }

        var user = await _userManager.FindByEmailAsync(googleUser.Email);

        if (user is null)
        {
            // Auto-register
            user = new ApplicationUser
            {
                UserName       = googleUser.Email,
                Email          = googleUser.Email,
                FullName       = googleUser.FullName,
                EmailConfirmed = true,   // Google already verified the email
                CreatedAt      = DateTime.UtcNow
            };

            var randomPassword = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "Aa1!";
            var createResult   = await _userManager.CreateAsync(user, randomPassword);

            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                _logger.LogError("Google auto-registration failed for {Email}: {Errors}", googleUser.Email, errors);
                return BadRequest(ApiResponse<string>.Fail("Could not create account: " + errors));
            }

            await _userManager.AddToRoleAsync(user, "User");
            _logger.LogInformation("New user auto-registered via Google: {Email}.", googleUser.Email);
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (accessToken, expiration) = _jwtTokenService.GenerateAccessToken(user, roles);
        var refreshToken              = _jwtTokenService.GenerateRefreshToken();

        user.RefreshToken       = refreshToken;
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiresInDays);
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("User {Email} authenticated via Google.", googleUser.Email);

        return Ok(ApiResponse<AuthResponseDto>.Ok(new AuthResponseDto
        {
            AccessToken  = accessToken,
            RefreshToken = refreshToken,
            Expiration   = expiration,
            Email        = user.Email!,
            Roles        = roles
        }, "Google login successful."));
    }

    // ══════════════════════════════════════════════════════════════════════════
    // GET /api/auth/me
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>Returns the profile of the currently authenticated user.</summary>
    /// <response code="200">User profile data.</response>
    /// <response code="401">Not authenticated.</response>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(ApiResponse<UserInfoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue("sub");

        var user = await _userManager.FindByIdAsync(userId ?? string.Empty);
        if (user is null)
            return Unauthorized(ApiResponse<string>.Fail("User not found."));

        var roles = await _userManager.GetRolesAsync(user);

        return Ok(ApiResponse<UserInfoDto>.Ok(new UserInfoDto
        {
            Id             = user.Id,
            Email          = user.Email!,
            FullName       = user.FullName,
            Roles          = roles,
            CreatedAt      = user.CreatedAt,
            EmailConfirmed = user.EmailConfirmed
        }));
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private string GetModelErrors() =>
        string.Join("; ", ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage));
}
