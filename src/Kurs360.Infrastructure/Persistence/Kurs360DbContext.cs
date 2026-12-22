using Kurs360.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Infrastructure.Persistence;

public class Kurs360DbContext(DbContextOptions<Kurs360DbContext> options, ITenantProvider tenant) : DbContext(options)
{
    // Query filter'larda kullanılır; her istekte güncel değer okunur.
    private Guid? CurrentInstitutionId => tenant.InstitutionId;

    public DbSet<Institution> Institutions => Set<Institution>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<CourseType> CourseTypes => Set<CourseType>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Classroom> Classrooms => Set<Classroom>();
    public DbSet<Instructor> Instructors => Set<Instructor>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<LessonSession> LessonSessions => Set<LessonSession>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Installment> Installments => Set<Installment>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<OnlinePaymentAttempt> OnlinePaymentAttempts => Set<OnlinePaymentAttempt>();
    public DbSet<WhatsAppMessageLog> WhatsAppMessages => Set<WhatsAppMessageLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Institution>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.OwnsOne(x => x.Settings);
        });

        b.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Ignore(x => x.IsParentOrStudent);
        });

        b.Entity<CourseType>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Course>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.HasOne(x => x.CourseType).WithMany().HasForeignKey(x => x.CourseTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Classroom>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Instructor>().Property(x => x.FullName).HasMaxLength(200);
        b.Entity<Guardian>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.HasMany(x => x.Students).WithOne(x => x.Guardian).HasForeignKey(x => x.GuardianId).OnDelete(DeleteBehavior.SetNull);
        });
        b.Entity<Student>().Property(x => x.FullName).HasMaxLength(200);

        b.Entity<LessonSession>(e =>
        {
            e.HasIndex(x => new { x.InstitutionId, x.StartsAt });
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Instructor).WithMany().HasForeignKey(x => x.InstructorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Classroom).WithMany().HasForeignKey(x => x.ClassroomId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Enrollment>(e =>
        {
            e.Property(x => x.ListPrice).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Ignore(x => x.NetPrice);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Campaign).WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Installments).WithOne(x => x.Enrollment).HasForeignKey(x => x.EnrollmentId);
        });

        b.Entity<Installment>(e =>
        {
            e.HasIndex(x => new { x.InstitutionId, x.DueDate });
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Ignore(x => x.Remaining);
            e.Ignore(x => x.IsPaid);
            e.HasMany(x => x.Payments).WithOne(x => x.Installment).HasForeignKey(x => x.InstallmentId);
        });
        b.Entity<Payment>().Property(x => x.Amount).HasPrecision(18, 2);
        b.Entity<WhatsAppMessageLog>(e =>
        {
            e.HasIndex(x => new { x.InstitutionId, x.InstallmentId, x.CreatedAt });
            e.HasIndex(x => new { x.InstitutionId, x.LessonSessionId });
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.ProviderMessageId).HasMaxLength(200);
            e.Property(x => x.Error).HasMaxLength(500);
        });
        b.Entity<OnlinePaymentAttempt>(e =>
        {
            e.HasIndex(x => x.Token).IsUnique();
            e.Property(x => x.Token).HasMaxLength(200);
            e.Property(x => x.FailureReason).HasMaxLength(500);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Ignore(x => x.IsFinal);
            e.HasOne(x => x.Installment).WithMany().HasForeignKey(x => x.InstallmentId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Campaign>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.PrimitiveCollection(x => x.CourseIds);
        });

        // Kurum izolasyonu: her tenant kaydı yalnızca kendi kurumunun kullanıcılarına görünür.
        // Giriş yapılmamışsa hiçbir kayıt görünmez; giriş/kayıt uçları IgnoreQueryFilters kullanır.
        ApplyTenantFilter<AppUser>(b);
        ApplyTenantFilter<CourseType>(b);
        ApplyTenantFilter<Course>(b);
        ApplyTenantFilter<Classroom>(b);
        ApplyTenantFilter<Instructor>(b);
        ApplyTenantFilter<Guardian>(b);
        ApplyTenantFilter<Student>(b);
        ApplyTenantFilter<LessonSession>(b);
        ApplyTenantFilter<Enrollment>(b);
        ApplyTenantFilter<Installment>(b);
        ApplyTenantFilter<Payment>(b);
        ApplyTenantFilter<Campaign>(b);
        ApplyTenantFilter<OnlinePaymentAttempt>(b);
        ApplyTenantFilter<WhatsAppMessageLog>(b);
    }

    private void ApplyTenantFilter<T>(ModelBuilder b) where T : TenantEntity =>
        b.Entity<T>().HasQueryFilter(e => e.InstitutionId == CurrentInstitutionId);
}
