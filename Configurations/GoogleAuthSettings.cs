namespace JwtAuthApi.Configurations;

/// <summary>Google OAuth configuration settings bound from appsettings.json.</summary>
public class GoogleAuthSettings
{
    public const string SectionName = "GoogleAuthSettings";

    public string ClientId { get; set; } = string.Empty;
}
