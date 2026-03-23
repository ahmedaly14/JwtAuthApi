namespace JwtAuthApi.Services;

/// <summary>Contract for sending transactional emails.</summary>
public interface IEmailService
{
    /// <summary>Sends a raw HTML email.</summary>
    Task SendEmailAsync(string to, string subject, string htmlBody);

    /// <summary>Sends the account confirmation email with the given link.</summary>
    Task SendConfirmationEmailAsync(string email, string confirmLink);

    /// <summary>Sends the password reset email with the given link.</summary>
    Task SendPasswordResetEmailAsync(string email, string resetLink);
}
