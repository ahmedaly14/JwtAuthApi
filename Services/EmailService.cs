using JwtAuthApi.Configurations;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace JwtAuthApi.Services;

/// <inheritdoc />
public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IOptions<EmailSettings> emailOptions, ILogger<EmailService> logger)
    {
        _settings = emailOptions.Value;
        _logger   = logger;
    }

    /// <inheritdoc />
    public async Task SendEmailAsync(string to, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body    = new TextPart("html") { Text = htmlBody };

        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(_settings.SenderEmail, _settings.SenderPassword);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            _logger.LogInformation("Email sent to {Recipient} with subject '{Subject}'.", to, subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {Recipient}.", to);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task SendConfirmationEmailAsync(string email, string confirmLink)
    {
        var html = $"""
            <html><body style="font-family:sans-serif;max-width:600px;margin:auto">
              <h2>Confirm Your Email</h2>
              <p>Thank you for registering! Please confirm your email address by clicking the button below.</p>
              <a href="{confirmLink}"
                 style="display:inline-block;padding:12px 24px;background:#4F46E5;color:#fff;
                        text-decoration:none;border-radius:6px;font-weight:bold">
                Confirm Email
              </a>
              <p style="margin-top:16px;color:#666">If you did not create an account, you can safely ignore this email.</p>
              <p style="color:#666">This link expires in 24 hours.</p>
            </body></html>
            """;

        await SendEmailAsync(email, "Confirm your email address", html);
    }

    /// <inheritdoc />
    public async Task SendPasswordResetEmailAsync(string email, string resetLink)
    {
        var html = $"""
            <html><body style="font-family:sans-serif;max-width:600px;margin:auto">
              <h2>Reset Your Password</h2>
              <p>We received a request to reset your password. Click the button below to proceed.</p>
              <a href="{resetLink}"
                 style="display:inline-block;padding:12px 24px;background:#DC2626;color:#fff;
                        text-decoration:none;border-radius:6px;font-weight:bold">
                Reset Password
              </a>
              <p style="margin-top:16px;color:#666">If you did not request this, please ignore this email.</p>
              <p style="color:#666">This link expires in 1 hour.</p>
            </body></html>
            """;

        await SendEmailAsync(email, "Reset your password", html);
    }
}
