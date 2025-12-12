namespace Backend.Models;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4
}

public sealed class Course
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

public sealed class Student
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Course IDs the student is enrolled in.
    /// </summary>
    public HashSet<Guid> CourseIds { get; init; } = new();
}

public sealed class AttendanceRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public Guid CourseId { get; init; }
    public DateOnly Date { get; init; }
    public AttendanceStatus Status { get; set; }
}

public sealed record CreateStudentRequest(
    string FirstName,
    string LastName,
    string Email
);

public sealed record UpdateStudentRequest(
    string FirstName,
    string LastName,
    string Email
);

public sealed record CreateCourseRequest(
    string Code,
    string Title
);

public sealed record EnrollStudentRequest(
    Guid CourseId
);

public sealed record MarkAttendanceRequest(
    Guid StudentId,
    Guid CourseId,
    DateOnly Date,
    AttendanceStatus Status
);

