namespace Kurs360.Domain.Entities;

public class Guardian : TenantEntity
{
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public string? Email { get; set; }
    public List<Student> Students { get; set; } = [];
}

public class Student : TenantEntity
{
    public required string FullName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Phone { get; set; }
    public Guid? GuardianId { get; set; }
    public Guardian? Guardian { get; set; }
}

public enum UserRole
{
    Admin = 1,
    Staff = 2,
    Guardian = 3,
    Student = 4
}

public class AppUser : TenantEntity
{
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public required string FullName { get; set; }
    public UserRole Role { get; set; }
    /// <summary>Rol Guardian ise bağlı veli kaydı.</summary>
    public Guid? GuardianId { get; set; }
    /// <summary>Rol Student ise bağlı öğrenci kaydı.</summary>
    public Guid? StudentId { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Şifre her değiştiğinde artar; eski sürümle verilmiş token'lar geçersiz olur.</summary>
    public int TokenVersion { get; set; }

    public bool IsParentOrStudent => Role is UserRole.Guardian or UserRole.Student;
}
