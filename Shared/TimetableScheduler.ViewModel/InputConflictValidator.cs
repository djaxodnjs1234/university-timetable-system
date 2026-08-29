using TimetableScheduler.Domain;

namespace TimetableScheduler.ViewModel;

public static class InputConflictValidator
{
    private static readonly string[] DayNames = { "월요일", "화요일", "수요일", "목요일", "금요일" };

    public static string? FindProfessorUnavailableConflict(
        IEnumerable<Course> courses,
        IEnumerable<Professor> professors)
    {
        foreach (var professor in professors)
        {
            var conflict = FindProfessorUnavailableConflict(
                courses,
                professor.Id,
                professor.Name,
                professor.UnavailableSlots);
            if (conflict is not null)
                return conflict;
        }

        return null;
    }

    public static string? FindProfessorUnavailableConflict(
        IEnumerable<Course> courses,
        string professorId,
        string professorName,
        IEnumerable<TimeSlot> unavailableSlots)
    {
        var unavailable = unavailableSlots.ToHashSet();
        foreach (var course in courses.Where(course =>
                     string.Equals(course.ProfessorId, professorId, StringComparison.Ordinal)
                     || course.CoteachProfs.Contains(professorId, StringComparer.Ordinal)))
        {
            foreach (var slot in course.FixedSlots.Where(unavailable.Contains))
            {
                return $"{CourseLabel(course)}의 고정시간이 {SlotLabel(slot)}로 설정되어 있지만, " +
                       $"담당 교수 '{professorName}'의 불가능 시간과 겹칩니다.";
            }
        }

        return null;
    }

    private static string CourseLabel(Course course) =>
        course.Section > 0 ? $"'{course.Name}' {course.Section}분반" : $"'{course.Name}'";

    private static string SlotLabel(TimeSlot slot) =>
        $"{DayNames.ElementAtOrDefault(slot.Day) ?? $"{slot.Day + 1}일차"} {slot.Period}교시";
}
