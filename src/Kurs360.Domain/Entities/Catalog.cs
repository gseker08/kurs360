namespace Kurs360.Domain.Entities;

/// <summary>Kurumun tanımladığı kurs türü: Dil kursu, Sınav hazırlık, Müzik...</summary>
public class CourseType : TenantEntity
{
    public required string Name { get; set; }
}

public enum LessonKind
{
    Group = 1,
    Individual = 2,
    Workshop = 3
}

public class Course : TenantEntity
{
    public required string Name { get; set; }
    public Guid CourseTypeId { get; set; }
    public CourseType? CourseType { get; set; }
    public LessonKind Kind { get; set; } = LessonKind.Group;
    public decimal Price { get; set; }
    public int Capacity { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public class Classroom : TenantEntity
{
    public required string Name { get; set; }
    public int Capacity { get; set; }
}

public class Instructor : TenantEntity
{
    public required string FullName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
}
