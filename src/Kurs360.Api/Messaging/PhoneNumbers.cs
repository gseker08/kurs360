using System.Text.RegularExpressions;

namespace Kurs360.Api.Messaging;

public static partial class PhoneNumbers
{
    /// <summary>Türkiye cep numarasını uluslararası biçime (örn. 905551112233) çevirir; geçersizse null.</summary>
    public static string? ToWhatsAppNumber(string? phone)
    {
        var digits = NonDigits().Replace(phone ?? "", "");
        if (digits.Length == 12 && digits.StartsWith("905")) return digits;
        if (digits.Length == 11 && digits.StartsWith("05")) return "9" + digits;
        if (digits.Length == 10 && digits.StartsWith('5')) return "90" + digits;
        return null;
    }

    [GeneratedRegex(@"\D")]
    private static partial Regex NonDigits();
}
