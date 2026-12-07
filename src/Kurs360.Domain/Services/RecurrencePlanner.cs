namespace Kurs360.Domain.Services;

public static class RecurrencePlanner
{
    public const int MaxOccurrences = 366;

    /// <summary>
    /// İlk dersten başlayıp bitiş tarihine kadar (dahil), seçilen haftanın günlerine düşen ders başlangıçlarını üretir.
    /// Gün seçilmezse ilk dersin günü kullanılır.
    /// </summary>
    public static List<DateTime> Expand(DateTime firstStart, IReadOnlyCollection<DayOfWeek>? daysOfWeek, DateOnly until)
    {
        var days = daysOfWeek is { Count: > 0 } ? daysOfWeek.ToHashSet() : [firstStart.DayOfWeek];
        var result = new List<DateTime>();
        for (var day = firstStart; DateOnly.FromDateTime(day) <= until; day = day.AddDays(1))
        {
            if (!days.Contains(day.DayOfWeek)) continue;
            if (result.Count == MaxOccurrences)
                throw new ArgumentException($"Tek seferde en fazla {MaxOccurrences} ders planlanabilir.");
            result.Add(day);
        }
        return result;
    }
}
