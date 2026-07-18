using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TimetableScheduler.Mock.Models;

namespace TimetableScheduler.Mock;

internal static class MockDataFactory
{
    private static readonly DateTimeOffset SeedTime = new(2026, 7, 18, 10, 32, 0, TimeSpan.FromHours(9));

    public static IReadOnlyList<MockProject> CreateProjects() =>
    [
        Project("project-2026-1-major", "2026-1학기 전공 시간표", 2026, "1학기", "작성 중", 86, 3, 7),
        Project("project-2026-1-liberal", "2026-1학기 교양 시간표", 2026, "1학기", "검토 중", 72, 1, 2),
        Project("project-2025-2-major", "2025-2학기 전공 시간표", 2025, "2학기", "확정", 100, 0, 1),
        Project("project-2025-1-major", "2025-1학기 전공 시간표", 2025, "1학기", "확정", 100, 0, 0),
        Project("project-2024-2-major", "2024-2학기 전공 시간표", 2024, "2학기", "승인 대기", 93, 0, 2),
        Project("project-2024-1-major", "2024-1학기 전공 시간표", 2024, "1학기", "확정", 100, 0, 0),
        Project("project-2023-2-major", "2023-2학기 전공 시간표", 2023, "2학기", "확정", 100, 0, 0),
        Project("project-test", "테스트 시간표", 2026, "여름학기", "오류", 32, 2, 1)
    ];

    public static IReadOnlyList<MockUser> CreateUsers() =>
    [
        User("user-hong","홍길동","hong@example.com","학과 관리자","활성",8), User("user-kim","김민수","kim@example.com","편집자","활성",5), User("user-lee","이지은","lee@example.com","승인자","활성",4), User("user-park","박서준","park@example.com","조회자","활성",3), User("user-choi","최유진","choi@example.com","학교 관리자","활성",7), User("user-jung","정하늘","jung@example.com","편집자","비활성",2), User("user-han","한지우","han@example.com","조회자","초대 대기",0)
    ];

    public static IReadOnlyList<MockProfessor> CreateProfessors()
    {
        string[] names = ["김교수","이교수","박교수","최교수","정교수","한교수","윤교수","조교수","장교수","임교수"];
        string[] ids = ["kim","lee","park","choi","jung","han","yoon","cho","jang","lim"];
        return names.Select((name, index) => new MockProfessor { Id = $"prof-{ids[index]}", Name = name, Department = "컴퓨터공학과", ProfessorType = index is 3 or 7 ? "외래" : "전임", Email = $"prof{index + 1}@example.com", Phone = "02-0000-0000", IsVisiting = index is 3 or 7, MaxTeachingDays = 3 + index % 2, MaxConsecutiveClasses = 2 + index % 2, UnavailableSlotIds = new(["MON-1", $"TUE-{2 + index % 4}"]), PreferredSlotIds = new(["WED-3", "THU-5"]), UnavailableRoomIds = new(index % 3 == 0 ? ["room-eng-301"] : []), Status = index == 8 ? "시간 미입력" : "정상" }).ToArray();
    }

    public static IReadOnlyList<MockRoom> CreateRooms()
    {
        (string Id, string Building, string Number, int Capacity, string Type, bool Lab)[] data =
        [("room-eng-101","공학관","101",60,"일반 강의실",false),("room-eng-102","공학관","102",40,"PC 실습실",true),("room-eng-201","공학관","201",80,"일반 강의실",false),("room-eng-202","공학관","202",50,"일반 강의실",false),("room-eng-301","공학관","301",40,"PC 실습실",true),("room-eng-302","공학관","302",70,"일반 강의실",false),("room-eng-401","공학관","401",45,"실험실",true),("room-eng-402","공학관","402",55,"일반 강의실",false),("room-sci-101","자연관","101",50,"일반 강의실",false),("room-sci-201","자연관","201",30,"실험실",true),("room-conv-301","융합관","301",100,"일반 강의실",false),("room-conv-401","융합관","401",60,"PC 실습실",true)];
        return data.Select((item, index) => new MockRoom { Id=item.Id, Building=item.Building, Number=item.Number, DisplayName=$"{item.Building} {item.Number}", Capacity=item.Capacity, RoomType=item.Type, IsLaboratory=item.Lab, IsEnabled=index != 11, Equipment=new(item.Lab?["PC","프로젝터"]:["프로젝터","전자칠판"]), AvailableSlotIds=new(["MON-1","MON-2","TUE-3","WED-6"]), Note=null }).ToArray();
    }

    public static IReadOnlyList<MockCourse> CreateCourses()
    {
        (string Code,string Name,int Grade,string Section,int Hours,string Block,int Prof,int Enrollment)[] rows =
        [("CSE201","자료구조",2,"A",3,"1+2",0,45),("CSE302","운영체제",3,"A",3,"3",1,55),("CSE303","데이터베이스",3,"B",3,"2+1",2,60),("CSE301","알고리즘",3,"A",3,"2",3,50),("CSE401","컴퓨터네트워크",4,"A",3,"1+2",4,80),("CSE402","인공지능",4,"A",3,"2+1",5,65),("CSE202","웹프로그래밍",2,"B",2,"2",6,40),("CSE404","캡스톤디자인",4,"A",3,"3",7,30),("CSE101","객체지향프로그래밍",1,"A",3,"1+2",8,70),("CSE203","컴퓨터구조",2,"A",3,"3",9,45),("CSE304","소프트웨어공학",3,"A",2,"2",0,55),("CSE305","정보보호",3,"B",3,"1+2",1,42),("CSE403","머신러닝",4,"A",3,"2+1",2,50),("CSE204","모바일프로그래밍",2,"A",2,"2",3,35),("CSE405","클라우드컴퓨팅",4,"B",3,"3",4,45),("CSE306","프로그래밍언어론",3,"A",3,"1+2",5,40),("CSE406","졸업프로젝트",4,"B",3,"3",6,25),("CSE205","오픈소스SW",2,"A",1,"1",7,35),("CSE407","빅데이터분석",4,"A",3,"2+1",8,60),("CSE408","전공세미나",1,"B",1,"1",9,30)];
        string[] profs=["prof-kim","prof-lee","prof-park","prof-choi","prof-jung","prof-han","prof-yoon","prof-cho","prof-jang","prof-lim"];
        string[] rooms=["room-eng-101","room-eng-102","room-eng-201","room-eng-202","room-eng-301","room-eng-302","room-eng-401","room-eng-402","room-sci-101","room-sci-201","room-conv-301","room-conv-401"];
        return rows.Select((row,index)=>new MockCourse { Id=$"course-{row.Code.ToLowerInvariant()}-{row.Section.ToLowerInvariant()}", Code=row.Code,Name=row.Name,Grade=row.Grade,Section=row.Section,WeeklyHours=row.Hours,BlockStructure=row.Block,CourseType=index%3==0?"전공필수":"전공선택",Department="컴퓨터공학과",PrimaryProfessorId=profs[row.Prof],CoteachProfessorIds=new(index is 4 or 7 ? [profs[(row.Prof+1)%10]] : []),ExpectedEnrollment=row.Enrollment,IsFixed=index is 0 or 4 or 7,FixedRoomIds=new(index is 0 or 4 ? [rooms[index%rooms.Length]] : []),UnavailableRoomIds=new(),AllowedRoomIds=new([rooms[index%rooms.Length],rooms[(index+1)%rooms.Length]]),Status=index==18?"입력 필요":"정상" }).ToArray();
    }

    public static IReadOnlyList<MockScheduleRule> CreateRules()
    {
        string[] hard=["교수 시간 중복 금지","강의실 시간 중복 금지","학년·분반 중복 금지","교수 불가시간","고정시간 유지","고정 강의실 유지","불가 강의실 금지","점심시간","블록 전체 범위","팀티칭 교수 충돌","Cross 외 학년 중복 금지","동일 과목·분반·교수 동일 요일 중복 금지"];
        string[] soft=["월요일 오전 최소화","금요일 오후 최소화","교수 요일 집중","교수 공강 최소화","외래교수 연속 배치","강의실 이동 최소화","기존 시간표 변경 최소화"];
        return hard.Select((name,i)=>Rule($"rule-hc-{i+1:00}",i==11?"HC-20":$"HC-{i+1:00}",name,"필수 제약조건",true)).Concat(soft.Select((name,i)=>Rule($"rule-sc-{i+1:00}",$"SC-{i+1:00}",name,"선호 조건",false))).ToArray();
    }

    public static IReadOnlyList<MockTimetable> CreateTimetables(IReadOnlyList<MockCourse> courses)
    {
        string[] names=["2026-1학기 전공 시간표 최종안","2026-1학기 전공 시간표 후보 1","2026-1학기 최소 변경안","2025-2학기 전공 시간표","2025-1학기 전공 시간표","2024-2학기 전공 시간표","2024-1학기 전공 시간표","테스트 시간표"];
        var assignments=CreateAssignments(courses);
        var links=new ObservableCollection<MockCrossLink> { new() { Id="cross-cse301-cse303",TimetableId="timetable-working-2026-1",FirstAssignmentId="assignment-cse301-wed-6",SecondAssignmentId="assignment-cse303-wed-6",Status="정상" } };
        return names.Select((name,index)=>new MockTimetable { Id=index==0?"timetable-working-2026-1":$"timetable-{index+1:00}",ProjectId=index<3?"project-2026-1-major":index==7?"project-test":"project-2025-2-major",Name=name,Status=index==0?"작성 중":index==1?"검토 중":index==2?"승인 대기":"확정",AcademicYear=index<3?2026:2025,Semester=index<3?"1학기":"2학기",Department="컴퓨터공학과",CreatedAt=SeedTime.AddDays(-30-index),UpdatedAt=SeedTime.AddDays(-index),AuthorUserId="user-hong",ErrorCount=index==0?3:0,WarningCount=index==0?7:index%3,Assignments=index==0?assignments:new(),CrossLinks=index==0?links:new() }).ToArray();
    }

    public static IReadOnlyList<MockSolution> CreateSolutions() => Enumerable.Range(1,10).Select(index=>new MockSolution { Id=$"solution-{index:00}",ProjectId="project-2026-1-major",TimetableId=index==1?"timetable-working-2026-1":$"timetable-{Math.Min(index,8):00}",Rank=index,TotalScore=94.2-(index-1)*1.1,HardErrorCount=0,WarningCount=index==1?1:index%4,ProfessorGapHours=7+index,RoomUtilizationPercent=82-(index%5),ChangePercent=12+(index-1)*3,MondayMorningCount=2+index%3,FridayAfternoonCount=index%4,IsRecommended=index==1,IsKept=index==1,IsSelected=index==1,Summary=index==1?"추천 · 변경량과 경고의 균형":"비교용 후보" }).ToArray();

    public static IReadOnlyList<MockValidationIssue> CreateIssues() { string[] titles=["교수 없는 교과목","교수 불가시간 충돌","고정시간 충돌","강의실 동시 사용","강의실 정원 부족","Cross 무결성","없는 강의실 참조","동일 과목 동일 요일 중복","점심시간 위반","팀티칭 교수 충돌","고정 강의실 위반","블록 범위 오류","대학원 시간대 경고","교수 희망시간 미충족","강의실 이동 증가"]; return titles.Select((title,i)=>new MockValidationIssue { Id=$"issue-{i+1:00}",ProjectId="project-2026-1-major",TimetableId="timetable-working-2026-1",AssignmentId=i<12?(i==2?"assignment-cse301-wed-6":i==3?"assignment-cse303-wed-6":$"assignment-{i+1:00}"):null,RuleCode=i<12?$"HC-{i+1:00}":$"SC-{i-11:00}",Severity=i<3?"Error":i<12?"Warning":"Info",Title=title,TargetType="교과목",TargetId="course-cse201-a",TargetDisplay="자료구조 A분반",LocationDisplay="월요일 2교시",Description=$"{title} 상태를 확인하세요.",ResolutionHint="관련 데이터를 수정하세요.",Status="미해결",BlocksSave=i<3 }).ToArray(); }
    public static IReadOnlyList<MockHistoryEntry> CreateHistory() { string[] actions=["생성","수정","이동","저장","승인"]; return Enumerable.Range(1,20).Select(i=>new MockHistoryEntry { Id=$"history-{i:0000}",ProjectId="project-2026-1-major",UserId=i%2==0?"user-hong":"user-kim",ChangedAt=SeedTime.AddHours(-i),TargetType="시간표",TargetId="timetable-working-2026-1",TargetDisplay="2026-1학기 전공 시간표",Action=actions[i%5],Summary=$"변경 이력 {i}",BeforeValue="월요일 2교시",AfterValue="화요일 3교시",Version=$"v1.{i}",Status="정상",CanRestore=i%3!=0 }).ToArray(); }
    public static IReadOnlyList<MockBackup> CreateBackups() => Enumerable.Range(1,8).Select(i=>new MockBackup { Id=$"backup-202607{18-i:00}-{942-i:0000}",Name=i==1?"자동 백업 2026-07-18 09:42":$"자동 백업 2026-07-{18-i:00}",CreatedAt=SeedTime.AddDays(-(i-1)),Type=i==1?"자동":"수동",IncludedData="프로젝트, 시간표, 설정",SizeBytes=250_000_000L+i*10_000_000L,AppVersion="1.0.0",Status="정상",PathDisplay="C:\\Timetable\\Backups",CreatedByUserId="user-hong",CanRestore=true }).ToArray();
    public static IReadOnlyList<MockNotification> CreateNotifications() { string[] t=["시간표 검증이 완료되었습니다.","자동 편성 후보 5개가 생성되었습니다.","프로젝트가 저장되었습니다.","승인 요청이 도착했습니다.","교수 불가시간 충돌이 발견되었습니다.","자동 백업이 완료되었습니다.","새 앱 업데이트가 있습니다.","Excel 가져오기가 완료되었습니다.","시간표 내보내기가 완료되었습니다.","프로젝트가 복제되었습니다."]; return t.Select((title,i)=>new MockNotification { Id=$"notification-{i+1:0000}",Category=i==3?"승인":"프로젝트",Severity=i==4?"Error":"Info",Title=title,Description="2026-1학기 전공 시간표 관련 알림입니다.",ProjectName="2026-1학기 전공 시간표",CreatedAt=SeedTime.AddMinutes(-i*10),IsRead=i>3 }).ToArray(); }
    public static IReadOnlyList<MockAcademicEvent> CreateEvents() => [new(){Id="event-01",Name="개강일",Date=new(2026,3,2,0,0,0,TimeSpan.FromHours(9)),Type="학사",Description="1학기 개강"},new(){Id="event-02",Name="중간고사",Date=new(2026,4,20,0,0,0,TimeSpan.FromHours(9)),Type="시험",Description="중간고사"},new(){Id="event-03",Name="학과 행사",Date=new(2026,5,6,0,0,0,TimeSpan.FromHours(9)),Type="행사",Description="학과 행사"},new(){Id="event-04",Name="임시 휴강",Date=new(2026,5,18,0,0,0,TimeSpan.FromHours(9)),Type="휴강",Description="임시 휴강"},new(){Id="event-05",Name="기말고사",Date=new(2026,6,15,0,0,0,TimeSpan.FromHours(9)),Type="시험",Description="기말고사"},new(){Id="event-06",Name="종강",Date=new(2026,6,19,0,0,0,TimeSpan.FromHours(9)),Type="학사",Description="1학기 종강"}];
    public static IReadOnlyList<MockPeriod> CreatePeriods() => Enumerable.Range(1,9).Select(i=>new MockPeriod { Number=i,StartTime=$"{8+i:00}:00",EndTime=$"{8+i:00}:50",IsEnabled=true,IsLunch=i==4,IsNight=i>=8 }).ToArray();

    private static MockProject Project(string id,string name,int year,string semester,string status,int progress,int errors,int warnings)=>new(){Id=id,Name=name,AcademicYear=year,Semester=semester,University="한빛대학교",Department="컴퓨터공학과",OwnerUserId="user-hong",Status=status,ProgressPercent=progress,ErrorCount=errors,WarningCount=warnings,CreatedAt=SeedTime.AddDays(-45),UpdatedAt=SeedTime,Description="교수용 시간표 편성 프로젝트"};
    private static MockUser User(string id,string name,string email,string role,string status,int count)=>new(){Id=id,Name=name,Email=email,University="한빛대학교",Department="컴퓨터공학과",Position="교수",Role=role,Status=status,CreatedAt=SeedTime.AddMonths(-4),LastLoginAt=SeedTime.AddHours(-2),ProjectCount=count};
    private static MockScheduleRule Rule(string id,string code,string name,string category,bool required)=>new(){Id=id,Code=code,Name=name,Category=category,Severity=required?"Error":"Info",Description=$"{name} 규칙입니다.",IsEnabled=true,IsRequired=required,Weight=required?100:60,Status="활성"};
    private static ObservableCollection<MockAssignment> CreateAssignments(IReadOnlyList<MockCourse> courses)
    {
        string[] days=["MON","TUE","WED","THU","FRI"]; var result=new ObservableCollection<MockAssignment>();
        string[] roomNumbers=["101","102","201","202","301","302","401","402"];
        for(int i=0;i<30;i++){ var course=courses[i%courses.Count]; int duration=i%5==0?3:i%3==0?1:2; int start=i%5==2?6:1+(i*2)%7; if(start+duration-1>9)start=6; string id=i==3?"assignment-cse303-wed-6":i==2?"assignment-cse301-wed-6":$"assignment-{i+1:00}"; string day=i is 2 or 3?"WED":days[i%5]; var roomIds=i==7?new string[]{"room-eng-301","room-eng-302"}:new string[]{$"room-eng-{roomNumbers[i%8]}"}; result.Add(new MockAssignment{Id=id,TimetableId="timetable-working-2026-1",CourseId=course.Id,Day=day,StartPeriod=i is 2 or 3?6:start,Duration=i is 2 or 3?2:duration,RoomIds=new(roomIds),PrimaryProfessorId=course.PrimaryProfessorId,CoteachProfessorIds=new(course.CoteachProfessorIds),IsFixed=course.IsFixed,HasWarning=i==4,HasError=i==9,WarningCode=i==4?"SC-04":null}); }
        return result;
    }
}
