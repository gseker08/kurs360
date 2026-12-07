using Kurs360.Domain.Entities;

namespace Kurs360.Domain.Services;

public static class InstallmentPlanner
{
    /// <summary>
    /// Net tutarı aylık eşit taksitlere böler. Kuruş farkı son taksite eklenir.
    /// </summary>
    public static List<Installment> Create(Enrollment enrollment, int count, DateOnly firstDueDate)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "Taksit sayısı en az 1 olmalı.");
        var total = enrollment.NetPrice;
        var baseAmount = Math.Floor(total / count * 100m) / 100m;
        var result = new List<Installment>(count);
        for (var i = 0; i < count; i++)
        {
            var amount = i == count - 1 ? total - baseAmount * (count - 1) : baseAmount;
            result.Add(new Installment
            {
                InstitutionId = enrollment.InstitutionId,
                EnrollmentId = enrollment.Id,
                Number = i + 1,
                DueDate = firstDueDate.AddMonths(i),
                Amount = amount
            });
        }
        return result;
    }
}
