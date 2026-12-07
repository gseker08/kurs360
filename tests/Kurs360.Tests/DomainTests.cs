using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;

namespace Kurs360.Tests;

public class CampaignTests
{
    [Fact]
    public void Percentage_discount_is_rounded_to_kurus()
    {
        var c = new Campaign { Name = "Kardeş", DiscountType = DiscountType.Percentage, Value = 15 };
        Assert.Equal(1063.35m, c.CalculateDiscount(7089m));
    }

    [Fact]
    public void Fixed_discount_never_exceeds_price()
    {
        var c = new Campaign { Name = "Arkadaşını getir", DiscountType = DiscountType.FixedAmount, Value = 500 };
        Assert.Equal(300m, c.CalculateDiscount(300m));
    }

    [Fact]
    public void Active_only_within_dates_and_when_enabled()
    {
        var c = new Campaign { Name = "Erken kayıt", DiscountType = DiscountType.Percentage, Value = 10,
            StartDate = new(2026, 12, 1), EndDate = new(2026, 12, 31) };
        Assert.True(c.IsActiveOn(new(2026, 12, 31)));
        Assert.False(c.IsActiveOn(new(2027, 1, 1)));
        c.IsEnabled = false;
        Assert.False(c.IsActiveOn(new(2026, 12, 15)));
    }

    [Fact]
    public void Empty_course_list_means_all_courses()
    {
        var courseId = Guid.NewGuid();
        var all = new Campaign { Name = "Genel" };
        var specific = new Campaign { Name = "Özel", CourseIds = [Guid.NewGuid()] };
        Assert.True(all.AppliesTo(courseId));
        Assert.False(specific.AppliesTo(courseId));
    }
}

public class InstallmentPlannerTests
{
    [Fact]
    public void Splits_net_price_monthly_and_puts_remainder_on_last()
    {
        var e = new Enrollment { ListPrice = 10000m, DiscountAmount = 1500m };
        var plan = InstallmentPlanner.Create(e, 3, new DateOnly(2026, 1, 31));

        Assert.Equal([2833.33m, 2833.33m, 2833.34m], plan.Select(i => i.Amount));
        Assert.Equal(8500m, plan.Sum(i => i.Amount));
        Assert.Equal([new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31)], plan.Select(i => i.DueDate));
        Assert.Equal([1, 2, 3], plan.Select(i => i.Number));
    }

    [Fact]
    public void Overdue_days_are_counted_only_when_unpaid()
    {
        var i = new Installment { Amount = 2400m, DueDate = new(2026, 11, 25) };
        var today = new DateOnly(2026, 12, 7);
        Assert.Equal(12, i.DaysOverdue(today));
        i.PaidAmount = 2400m;
        Assert.False(i.IsOverdue(today));
    }
}

public class ScheduleConflictCheckerTests
{
    private static readonly Guid Room2 = Guid.NewGuid();
    private static readonly Guid Room3 = Guid.NewGuid();
    private static readonly Guid Elif = Guid.NewGuid();
    private static readonly Guid Murat = Guid.NewGuid();

    private static LessonSession At(int hour, int minutes, Guid room, Guid teacher) => new()
    {
        ClassroomId = room, InstructorId = teacher,
        StartsAt = new DateTime(2026, 12, 7, hour, 0, 0), EndsAt = new DateTime(2026, 12, 7, hour, 0, 0).AddMinutes(minutes)
    };

    [Fact]
    public void Same_room_overlap_is_a_conflict()
    {
        var existing = At(16, 90, Room2, Elif);
        var conflicts = ScheduleConflictChecker.Find(At(17, 60, Room2, Murat), [existing]);
        Assert.Equal([new ScheduleConflict(existing.Id, ConflictReason.Classroom)], conflicts);
    }

    [Fact]
    public void Same_instructor_overlap_is_a_conflict()
    {
        var existing = At(16, 90, Room2, Elif);
        var conflicts = ScheduleConflictChecker.Find(At(17, 60, Room3, Elif), [existing]);
        Assert.Single(conflicts, c => c.Reason == ConflictReason.Instructor);
    }

    [Fact]
    public void Back_to_back_and_cancelled_sessions_do_not_conflict()
    {
        var before = At(14, 60, Room2, Elif);
        var cancelled = At(15, 60, Room2, Elif);
        cancelled.Status = SessionStatus.Cancelled;
        Assert.Empty(ScheduleConflictChecker.Find(At(15, 60, Room2, Elif), [before, cancelled]));
    }

    [Fact]
    public void End_before_start_is_rejected()
    {
        var bad = At(15, 60, Room2, Elif);
        bad.EndsAt = bad.StartsAt;
        Assert.Throws<ArgumentException>(() => ScheduleConflictChecker.Find(bad, []));
    }
}
