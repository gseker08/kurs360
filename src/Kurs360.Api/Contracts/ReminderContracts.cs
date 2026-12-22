namespace Kurs360.Api.Contracts;

/// <summary>Bir hatırlatma isteğinin sonucu: kaç mesaj gitti, kaçı gitmedi, kaçı atlandı (telefon yok ya da yakın zamanda gönderilmiş).</summary>
public record ReminderResultDto(int Sent, int Failed, int Skipped, string? Error);
