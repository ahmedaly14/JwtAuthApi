using JwtAuthApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JwtAuthApi.Controllers;

/// <summary>Sample endpoints for testing role-based authorization.</summary>
[ApiController]
[Route("api/test")]
[Produces("application/json")]
public class TestController : ControllerBase
{
    private readonly ILogger<TestController> _logger;

    public TestController(ILogger<TestController> logger)
    {
        _logger = logger;
    }

    /// <summary>Public endpoint – no authentication required.</summary>
    /// <response code="200">Public response.</response>
    [HttpGet("public")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    public IActionResult Public()
    {
        _logger.LogInformation("Public endpoint accessed.");
        return Ok(ApiResponse<string>.Ok("Hello, anonymous visitor! 🌍", "Public endpoint."));
    }

    /// <summary>Requires the caller to be authenticated with the User or Admin role.</summary>
    /// <response code="200">Authorised response for users.</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="403">Authenticated but lacks required role.</response>
    [HttpGet("user-only")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult UserOnly()
    {
        var email = User.Identity?.Name ?? "unknown";
        _logger.LogInformation("User-only endpoint accessed by {Email}.", email);
        return Ok(ApiResponse<string>.Ok($"Hello, {email}! 👤 You have User or Admin access.", "User area."));
    }

    /// <summary>Requires the caller to be authenticated with the Admin role.</summary>
    /// <response code="200">Authorised response for admins.</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="403">Authenticated but not an Admin.</response>
    [HttpGet("admin-only")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult AdminOnly()
    {
        var email = User.Identity?.Name ?? "unknown";
        _logger.LogInformation("Admin-only endpoint accessed by {Email}.", email);
        return Ok(ApiResponse<string>.Ok($"Hello, {email}! 🔐 You have Admin access.", "Admin area."));
    }
}
