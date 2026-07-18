using System; using System.Collections.Generic; using System.Linq; using TimetableScheduler.Mock.Models;
namespace TimetableScheduler.Mock;
public static class MockDataIntegrityValidator
{
    public static MockDataIntegrityReport Validate(MockDataStore store)
    {
        var report=new MockDataIntegrityReport();
        Count(report,"프로젝트",store.Projects,8); Count(report,"교과목",store.Courses,20); Count(report,"교수",store.Professors,10); Count(report,"강의실",store.Rooms,12); Count(report,"후보",store.Solutions,10); Count(report,"시간표",store.Timetables,8); Count(report,"검증 문제",store.ValidationIssues,15); Count(report,"사용자",store.Users,7); Count(report,"변경 이력",store.HistoryEntries,20); Count(report,"백업",store.Backups,8); Count(report,"알림",store.Notifications,10);
        CheckIds(report,"프로젝트",store.Projects.Select(x=>x.Id)); CheckIds(report,"교과목",store.Courses.Select(x=>x.Id)); CheckIds(report,"교수",store.Professors.Select(x=>x.Id)); CheckIds(report,"강의실",store.Rooms.Select(x=>x.Id)); CheckIds(report,"시간표",store.Timetables.Select(x=>x.Id)); CheckIds(report,"후보",store.Solutions.Select(x=>x.Id)); CheckIds(report,"검증 문제",store.ValidationIssues.Select(x=>x.Id)); CheckIds(report,"사용자",store.Users.Select(x=>x.Id));
        foreach(var p in store.Projects) Ref(report,$"프로젝트 {p.Id}의 OwnerUserId",store.FindUser(p.OwnerUserId));
        foreach(var c in store.Courses){Ref(report,$"교과목 {c.Id}의 주 담당 교수",store.FindProfessor(c.PrimaryProfessorId)); foreach(var id in c.CoteachProfessorIds)Ref(report,$"교과목 {c.Id}의 팀티칭 교수",store.FindProfessor(id)); foreach(var id in c.FixedRoomIds.Concat(c.UnavailableRoomIds).Concat(c.AllowedRoomIds))Ref(report,$"교과목 {c.Id}의 강의실",store.FindRoom(id));}
        foreach(var t in store.Timetables){Ref(report,$"시간표 {t.Id}의 프로젝트",store.FindProject(t.ProjectId));Ref(report,$"시간표 {t.Id}의 작성자",store.FindUser(t.AuthorUserId));foreach(var a in t.Assignments){Ref(report,$"배정 {a.Id}의 교과목",store.FindCourse(a.CourseId));Ref(report,$"배정 {a.Id}의 교수",store.FindProfessor(a.PrimaryProfessorId));foreach(var r in a.RoomIds)Ref(report,$"배정 {a.Id}의 강의실",store.FindRoom(r));if(a.StartPeriod is <1 or >9||a.Duration is <1 or >3||a.EndPeriod>9||a.Day is not("MON" or "TUE" or "WED" or "THU" or "FRI"))report.Errors.Add($"배정 {a.Id}의 시간 범위가 올바르지 않습니다.");} foreach(var link in t.CrossLinks){var first=store.FindAssignment(link.FirstAssignmentId);var second=store.FindAssignment(link.SecondAssignmentId);Ref(report,$"Cross {link.Id} 첫 배정",first);Ref(report,$"Cross {link.Id} 둘째 배정",second);if(first is not null&&second is not null&&first.Duration!=second.Duration)report.Errors.Add($"Cross {link.Id}의 블록 길이가 다릅니다.");}}
        foreach(var s in store.Solutions){Ref(report,$"후보 {s.Id}의 프로젝트",store.FindProject(s.ProjectId));Ref(report,$"후보 {s.Id}의 시간표",store.FindTimetable(s.TimetableId));}
        foreach(var i in store.ValidationIssues){Ref(report,$"검증 문제 {i.Id}의 프로젝트",store.FindProject(i.ProjectId));if(i.TimetableId is not null)Ref(report,$"검증 문제 {i.Id}의 시간표",store.FindTimetable(i.TimetableId));if(i.AssignmentId is not null)Ref(report,$"검증 문제 {i.Id}의 배정",store.FindAssignment(i.AssignmentId));}
        foreach(var h in store.HistoryEntries){Ref(report,$"이력 {h.Id}의 사용자",store.FindUser(h.UserId));Ref(report,$"이력 {h.Id}의 프로젝트",store.FindProject(h.ProjectId));} foreach(var b in store.Backups)Ref(report,$"백업 {b.Id}의 생성자",store.FindUser(b.CreatedByUserId));
        Ref(report,"현재 프로젝트",store.CurrentProject);Ref(report,"현재 사용자",store.CurrentUser);Ref(report,"현재 시간표",store.CurrentTimetable);Ref(report,"현재 후보",store.CurrentSolution);
        return report;
    }
    private static void Count<T>(MockDataIntegrityReport r,string name,ICollection<T> values,int expected){if(values.Count!=expected)r.Errors.Add($"{name} 수량은 {expected}개여야 합니다. 현재 {values.Count}개");}
    private static void CheckIds(MockDataIntegrityReport r,string name,IEnumerable<string> ids){var all=ids.ToList();if(all.Any(string.IsNullOrWhiteSpace))r.Errors.Add($"{name}에 빈 ID가 있습니다.");if(all.GroupBy(x=>x).Any(g=>g.Count()>1))r.Errors.Add($"{name}에 중복 ID가 있습니다.");}
    private static void Ref(MockDataIntegrityReport r,string label,object? target){r.CheckedReferenceCount++;if(target is null)r.Errors.Add($"깨진 참조: {label}");}
}
