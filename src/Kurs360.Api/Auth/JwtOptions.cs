namespace Kurs360.Api.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "kurs360";
    public string Audience { get; set; } = "kurs360-mobile";
    /// <summary>En az 32 karakter. Üretimde user-secrets veya ortam değişkeni ile verin.</summary>
    public string Key { get; set; } = string.Empty;
    public int ExpiresMinutes { get; set; } = 60 * 12;
}
