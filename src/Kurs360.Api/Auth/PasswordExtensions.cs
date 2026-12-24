using Kurs360.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Kurs360.Api.Auth;

public static class PasswordExtensions
{
    /// <summary>Yeni şifreyi yazar ve hesabın bütün açık oturumlarını geçersiz kılar.</summary>
    public static void ChangePassword(this IPasswordHasher<AppUser> hasher, AppUser account, string newPassword)
    {
        account.PasswordHash = hasher.HashPassword(account, newPassword);
        account.TokenVersion++;
    }
}
