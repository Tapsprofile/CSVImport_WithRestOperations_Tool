using Backend.Models;

namespace Backend.Services.Interfaces;

public interface ISchoolStore
{
    IReadOnlyList<Student> GetStudents();
    Student? GetStudent(Guid studentId);
    Student CreateStudent(CreateStudentRequest request);
    Student? UpdateStudent(Guid studentId, UpdateStudentRequest request);
    bool DeleteStudent(Guid studentId);

    IReadOnlyList<Course> GetCourses();
    Course? GetCourse(Guid courseId);
    Course CreateCourse(CreateCourseRequest request);

    bool EnrollStudent(Guid studentId, Guid courseId);
    bool UnenrollStudent(Guid studentId, Guid courseId);

    AttendanceRecord? MarkAttendance(MarkAttendanceRequest request);
    IReadOnlyList<AttendanceRecord> GetAttendance(Guid? studentId = null, Guid? courseId = null, DateOnly? from = null, DateOnly? to = null);
}

