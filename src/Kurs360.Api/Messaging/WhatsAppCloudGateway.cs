using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Kurs360.Api.Messaging;

public class WhatsAppOptions
{
    /// <summary>Meta panelindeki "Phone number ID" (telefon numarası değil).</summary>
    public string PhoneNumberId { get; set; } = "";
    /// <summary>Kalıcı sistem kullanıcısı erişim belirteci.</summary>
    public string AccessToken { get; set; } = "";
    public string ApiVersion { get; set; } = "v21.0";
    public string Language { get; set; } = "tr";
    /// <summary>Meta'da önceden onaylatılmış şablon adları; gövdede sırayla {{1}}, {{2}}... değişkenleri beklenir.</summary>
    public string PaymentTemplate { get; set; } = "odeme_hatirlatma";
    public string LessonTemplate { get; set; } = "ders_hatirlatma";
}

public class WhatsAppCloudGateway(HttpClient http, IOptions<WhatsAppOptions> options, ILogger<WhatsAppCloudGateway> log) : IWhatsAppGateway
{
    private readonly WhatsAppOptions _o = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_o.PhoneNumberId) && !string.IsNullOrWhiteSpace(_o.AccessToken);
    public string PaymentTemplate => _o.PaymentTemplate;
    public string LessonTemplate => _o.LessonTemplate;

    public async Task<WhatsAppSendResult> SendTemplateAsync(string toNumber, string template, IReadOnlyList<string> bodyParameters, CancellationToken ct)
    {
        var body = new
        {
            messaging_product = "whatsapp",
            to = toNumber,
            type = "template",
            template = new
            {
                name = template,
                language = new { code = _o.Language },
                components = new[]
                {
                    new { type = "body", parameters = bodyParameters.Select(p => new { type = "text", text = p }).ToArray() }
                }
            }
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/{_o.ApiVersion}/{_o.PhoneNumberId}/messages")
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.AccessToken);

        try
        {
            using var res = await http.SendAsync(req, ct);
            var json = await res.Content.ReadAsStringAsync(ct);
            if (res.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(json);
                var id = doc.RootElement.TryGetProperty("messages", out var m) && m.GetArrayLength() > 0 ? m[0].GetProperty("id").GetString() : null;
                return new WhatsAppSendResult(true, id, null);
            }
            var error = ExtractError(json) ?? $"HTTP {(int)res.StatusCode}";
            log.LogWarning("WhatsApp gönderimi başarısız ({Status}): {Error}", (int)res.StatusCode, error);
            return new WhatsAppSendResult(false, null, error);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            log.LogError(ex, "WhatsApp isteği hata verdi");
            return new WhatsAppSendResult(false, null, "WhatsApp'a ulaşılamadı.");
        }
    }

    private static string? ExtractError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("message", out var m) ? m.GetString() : null;
        }
        catch (JsonException) { return null; }
    }
}
