using Kurs360.Api.Contracts;
using Kurs360.Domain.Services;
using Kurs360.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Reports;

public static class OverdueReport
{
    /// <summary>Geciken taksitler, riske ve gecikme gününe göre sıralı. Tutar süzmesi ve sıralama bellekte yapılır (SQLite decimal desteklemez).</summary>
    public static async Task<List<OverdueItemDto>> GetAsync(Kurs360DbContext db, DateOnly today, CancellationToken ct)
    {
        var rows = await db.Installments.AsNoTracking()
            .Where(i => i.DueDate < today)
            .Select(i => new
            {
                i.Id, i.Number, i.DueDate, i.Amount, i.PaidAmount,
                Count = i.Enrollment!.Installments.Count,
                StudentId = i.Enrollment.StudentId,
                StudentName = i.Enrollment.Student!.FullName,
                GuardianPhone = i.Enrollment.Student.Guardian != null ? i.Enrollment.Student.Guardian.Phone : null,
                CourseName = i.Enrollment.Course!.Name
            }).ToListAsync(ct);

        return rows.Where(r => r.Amount - r.PaidAmount > 0)
            .Select(r =>
            {
                var days = today.DayNumber - r.DueDate.DayNumber;
                return new OverdueItemDto(r.Id, r.StudentId, r.StudentName, r.GuardianPhone, r.CourseName,
                    r.Number, r.Count, r.DueDate, r.Amount - r.PaidAmount, days, PaymentRiskScorer.Score(days));
            })
            .OrderByDescending(x => x.Risk).ThenByDescending(x => x.DaysOverdue).ThenByDescending(x => x.Remaining)
            .ToList();
    }
}
