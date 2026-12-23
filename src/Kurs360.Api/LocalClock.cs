namespace Kurs360.Api;

/// <summary>
/// Kurumların yerel günü ve saati (Türkiye). Vade, kampanya ve ders saatleri yerel tutulur; bunlar UTC ile
/// karşılaştırılırsa gece 00:00-03:00 arasında gün bir geriden gelir. Kayıt zamanları (PaidAt, CreatedAt) UTC kalır.
/// </summary>
public static class LocalClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public static DateTime LocalNow(this TimeProvider clock) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone).DateTime, DateTimeKind.Unspecified);

    public static DateOnly LocalToday(this TimeProvider clock) => DateOnly.FromDateTime(clock.LocalNow());
}
