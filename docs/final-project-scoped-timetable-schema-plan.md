# 학기·프로젝트 기반 시간표 DB 최종 스키마 및 적용 계획

## 결론

이 계획은 현재 프로젝트에 적용할 수 있다. 다만 기존의 전역 작업공간,
중간 단계의 프로젝트 정규화 테이블, 저장 시간표 JSON을 한 번에 바꾸면 안
된다. 아래 16개 테이블을 최종 계약으로 삼고, 버전이 있는 SQLite 마이그레이션과
프로젝트 단위 저장으로 순차 전환한다.

`ProfessorAllowedRooms`를 제거했으므로 최초 17개 제안은 **최종 16개 테이블**이
된다. 교수의 강의실 제약은 저장하지 않으며, 교수 불가 시간만 관리한다.

## 확정 범위

- 로컬 단일 편집자용 WinUI 3 시간표 앱이다.
- 한 학기에는 여러 프로젝트가 있고, 모든 입력과 저장 시간표는 정확히 하나의
  프로젝트에 속한다.
- 프로젝트는 새로 시작, Excel에서 시작, 선택한 저장 시간표 전체 복제로 만든다.
- 자동 편성 후보, Solver 실행 로그, Undo/Redo, 사용자·권한, 승인, 감사 이력,
  백업 이력은 최종 비즈니스 스키마에 저장하지 않는다.
- HC/SC 규칙 정의와 가중치는 코드가 소유한다. 프로젝트에는 규칙 활성 상태와
  시간 정책만 저장한다.
- 고정 강의실이 여러 개이면 그 강의실들을 **모두 동시에 점유**한다. 여러 곳 중
  하나를 고르는 뜻이 아니다.
- 저장 시간표는 저장 당시 입력과 결과를 스냅샷으로 복원한다. 현재 프로젝트의
  나중 변경을 읽어 재조립하지 않는다.

## 최종 테이블 계약

### 1. `Semesters`

| 열 | 규칙 |
|---|---|
| `Id` | INTEGER PK |
| `AcademicYear` | NOT NULL |
| `SemesterNo` | NOT NULL, `CHECK (SemesterNo IN (1, 2))` |
| `Name` | NOT NULL |

`(AcademicYear, SemesterNo)`는 고유하다.

### 2. `Projects`

| 열 | 규칙 |
|---|---|
| `Id` | INTEGER PK |
| `SemesterId` | NOT NULL, `Semesters` FK |
| `Name` | NOT NULL |
| `Status` | NOT NULL, `CHECK (Status IN ('DRAFT', 'ARCHIVED'))` |
| `CreatedAt`, `UpdatedAt` | UTC ISO-8601 TEXT, NOT NULL |

`(SemesterId, Name)`은 고유하다. 일반적인 종료 방식은 삭제가 아니라
`ARCHIVED` 상태 전환이다.

### 3. `ProjectSettings`

`ProjectId`를 PK/FK로 사용한다. 프로젝트 생성 트랜잭션에서 반드시 한 행을
만든다.

- `SchedulePolicyJson`: 요일, 교시, 점심 등 시간 정책
- `ConstraintSettingsJson`: HC/SC 활성 상태만 저장

두 JSON에는 `SchemaVersion`을 포함하며, 코드가 역직렬화 전에 허용 값과 버전을
검증한다.

### 4. `Professors`

`Id`, `ProjectId`, 선택 `ProfessorCode`, `Name`, `UnavailableSlotsJson`을 둔다.
`UnavailableSlotsJson`은 시간표 슬롯 목록이며 기본값은 `[]`이다.

`(ProjectId, ProfessorCode)`는 고유하지만 SQLite의 NULL 고유 규칙을 이용해
코드 없는 교수는 여러 명 둘 수 있다. 교수별 허용 강의실 테이블은 만들지 않는다.

### 5. `Rooms`

`Id`, `ProjectId`, `RoomCode`, `Name`, `Capacity`, `IsLab`을 둔다.
`(ProjectId, RoomCode)`는 고유하다. `Capacity`는 0 이상, `IsLab`은 0 또는 1만
허용한다.

### 6. `Courses`

`Id`, `ProjectId`, `CourseCode`, `Name`, `Grade`, `CourseType`, `Department`를
둔다. `(ProjectId, CourseCode)`는 고유하다.

이 테이블은 교과목 자체이고, 분반마다 달라지는 담당 교수·시수·수강 인원은
다음 `CourseSections`에 둔다.

### 7. `CourseSections`

`Id`, `ProjectId`, `CourseId`, `SectionNo`, `Enrollment`, `HoursPerWeek`,
`IsSchoolFixed`, `SchoolFixedTargetGrade`를 둔다.

- `(ProjectId, CourseId)`는 `Courses(ProjectId, Id)`를 참조한다.
- `(ProjectId, CourseId, SectionNo)`는 고유하다.
- `HoursPerWeek`는 양수여야 한다.
- 학교 고정 수업은 담당 교수가 없을 수 있고, 일반 수업은 PRIMARY 담당 교수가
  정확히 한 명이어야 한다.

### 8. `CourseBlocks`

`Id`, `ProjectId`, `CourseSectionId`, `BlockNo`, `DurationPeriods`를 둔다.
`(ProjectId, CourseSectionId, BlockNo)`는 고유하다.

각 분반의 블록 길이 합은 `HoursPerWeek`와 같아야 한다. 이는 교시 정책에 따라
달라지는 규칙이므로 DB 체크만으로 처리하지 않고 입력 저장 검증에서도 확인한다.

### 9. `CourseSectionProfessors`

`ProjectId`, `CourseSectionId`, `ProfessorId`, `Role`을 둔다.

- `(ProjectId, CourseSectionId, ProfessorId)`는 PK다.
- `Role`은 `PRIMARY` 또는 `COTEACH`다.
- SQL 부분 고유 인덱스 `WHERE Role = 'PRIMARY'`로 분반당 PRIMARY를 최대 한 명만
  허용한다.
- 일반 수업의 PRIMARY가 정확히 한 명인지, 학교 고정 수업에는 담당 교수를 넣지
  않는지는 저장 서비스가 트랜잭션 안에서 검증한다.

### 10. `CourseRoomConstraints`

`ProjectId`, `CourseSectionId`, `RoomId`, `ConstraintType`을 둔다.

- **PK는 `(ProjectId, CourseSectionId, RoomId)`다.** 같은 방을 `FIXED_REQUIRED`와
  `UNAVAILABLE`로 동시에 저장할 수 없다.
- `ConstraintType`은 `FIXED_REQUIRED` 또는 `UNAVAILABLE`다.
- `FIXED_REQUIRED` 행이 N개면 수업이 열리는 모든 교시에 N개 강의실을 동시에
  점유한다. Solver의 기존 다중 고정 강의실 의미를 유지한다.
- `UNAVAILABLE`은 그 분반이 해당 강의실을 절대 쓰지 못하게 한다.

### 11. `FixedCourseSlots`

`ProjectId`, `CourseBlockId`, `DayOfWeek`, `StartPeriod`을 둔다.
`(ProjectId, CourseBlockId)`가 PK이므로 각 블록은 하나의 고정 시작 시각만 가진다.
요일·교시 범위, 점심 침범 여부, 블록 길이와의 일치는 저장 검증으로 확인한다.

### 12. `CrossGroups`

`Id`, `ProjectId`, `Name`을 둔다. `(ProjectId, Name)`은 고유하다.

### 13. `CrossGroupMembers`

`ProjectId`, `CrossGroupId`, `CourseId`, `MemberOrder`를 둔다.

- `(ProjectId, CrossGroupId, CourseId)`는 PK다.
- `(ProjectId, CrossGroupId, MemberOrder)`는 고유하다.
- 구성원은 최소 두 교과목이어야 하며, 순서는 Solver의 cyclic shift 의미다.

현재 UI가 Cross를 두 과목만 만들도록 제한할지, 세 과목 이상을 허용할지는 UI와
Solver가 같은 규칙을 사용하도록 구현 시 함께 확정한다. 테이블은 두 경우 모두
표현한다.

### 14. `RetakeScenarios`

`ProjectId`, `CurrentGrade`, `RetakeCourseId`를 두며, 세 열이 PK다.
`RetakeCourseId`는 교과목 단위 FK다.

### 15. `Timetables`

`Id`, `ProjectId`, `Name`, `CreatedAt`, `UpdatedAt`, `AssignmentsJson`,
`SnapshotJson`, `LunchPeriodsJson`을 둔다. `(ProjectId, Name)`은 고유하다.

세 JSON 열은 모두 NOT NULL이다.

- `AssignmentsJson`의 각 논리 수업 블록은 불변 `AssignmentId`,
  `CourseSectionSnapshotId`, `CourseBlockSnapshotId`, 요일, 시작 교시, 길이,
  점유 강의실 ID 목록을 가진다. 다중 강의실은 하나의 `AssignmentId`로 묶는다.
- `SnapshotJson`은 `SnapshotSchemaVersion`, `ProjectSettings`, 교수, 강의실,
  교과목, 분반, 블록, 담당 교수, 강의실 제약, 고정 시간, Cross, 재수강을 모두
  포함한다.
- `LunchPeriodsJson`은 유동 점심 정책에서 실제로 선택된 요일별 점심 교시를
  보존한다. 고정 점심 정책에서도 `{}`로 저장한다.

### 16. `TimetableManualCrossLinks`

`Id`, `TimetableId`, `PairKey`, `SourceAssignmentId`, `TargetAssignmentId`,
`PolicyType`을 둔다.

- `PairKey`는 두 `AssignmentId`를 정렬해 만든 정규화 키다.
- `(TimetableId, PairKey)`는 고유하다.
- `PolicyType`은 현재 `HC11_ONLY_EXCEPTION`만 허용한다.
- JSON 안에만 존재하는 배정을 참조하므로 SQL FK는 만들 수 없다. 대신 저장 및
  복원 시 두 AssignmentId가 해당 `AssignmentsJson`에 각각 한 번씩 존재하는지
  검증한다.

## DBML 물리 계약

아래 DBML이 구현과 스키마 계약 테스트의 기준이다. `PRIMARY` 담당 교수의 부분
고유 인덱스와 값 범위 검사는 DBML 밖의 SQLite DDL에서 추가한다.

```dbml
Table Semesters {
  Id integer [pk, increment]
  AcademicYear integer [not null]
  SemesterNo integer [not null, note: 'CHECK: 1 or 2']
  Name text [not null]

  indexes { (AcademicYear, SemesterNo) [unique] }
}

Table Projects {
  Id integer [pk, increment]
  SemesterId integer [not null, ref: > Semesters.Id]
  Name text [not null]
  Status text [not null, default: 'DRAFT', note: 'CHECK: DRAFT / ARCHIVED']
  CreatedAt text [not null, note: 'UTC ISO-8601']
  UpdatedAt text [not null, note: 'UTC ISO-8601']

  indexes { (SemesterId, Name) [unique] }
}

Table ProjectSettings {
  ProjectId integer [pk, ref: > Projects.Id]
  SchedulePolicyJson text [not null]
  ConstraintSettingsJson text [not null]
}

Table Professors {
  Id integer [pk, increment]
  ProjectId integer [not null, ref: > Projects.Id]
  ProfessorCode text
  Name text [not null]
  UnavailableSlotsJson text [not null, default: '[]']

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, ProfessorCode) [unique]
  }
}

Table Rooms {
  Id integer [pk, increment]
  ProjectId integer [not null, ref: > Projects.Id]
  RoomCode text [not null]
  Name text [not null]
  Capacity integer [not null, default: 0, note: 'CHECK: >= 0']
  IsLab integer [not null, default: 0, note: 'CHECK: 0 or 1']

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, RoomCode) [unique]
  }
}

Table Courses {
  Id integer [pk, increment]
  ProjectId integer [not null, ref: > Projects.Id]
  CourseCode text [not null]
  Name text [not null]
  Grade integer [not null]
  CourseType text [not null, note: '전필 / 전선 / 교양']
  Department text [not null, default: '']

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, CourseCode) [unique]
  }
}

Table CourseSections {
  Id integer [pk, increment]
  ProjectId integer [not null]
  CourseId integer [not null]
  SectionNo integer [not null, default: 1]
  Enrollment integer [not null, default: 0, note: 'CHECK: >= 0']
  HoursPerWeek integer [not null, note: 'CHECK: > 0']
  IsSchoolFixed integer [not null, default: 0, note: 'CHECK: 0 or 1']
  SchoolFixedTargetGrade integer [not null, default: 0]

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, CourseId, SectionNo) [unique]
  }
}

Table CourseBlocks {
  Id integer [pk, increment]
  ProjectId integer [not null]
  CourseSectionId integer [not null]
  BlockNo integer [not null]
  DurationPeriods integer [not null, note: 'CHECK: > 0']

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, CourseSectionId, BlockNo) [unique]
  }
}

Table CourseSectionProfessors {
  ProjectId integer [not null]
  CourseSectionId integer [not null]
  ProfessorId integer [not null]
  Role text [not null, note: 'CHECK: PRIMARY / COTEACH']

  indexes { (ProjectId, CourseSectionId, ProfessorId) [pk] }
}

Table CourseRoomConstraints {
  ProjectId integer [not null]
  CourseSectionId integer [not null]
  RoomId integer [not null]
  ConstraintType text [not null, note: 'CHECK: FIXED_REQUIRED / UNAVAILABLE']

  indexes { (ProjectId, CourseSectionId, RoomId) [pk] }
}

Table FixedCourseSlots {
  ProjectId integer [not null]
  CourseBlockId integer [not null]
  DayOfWeek integer [not null, note: '0=Mon ... 4=Fri']
  StartPeriod integer [not null]

  indexes { (ProjectId, CourseBlockId) [pk] }
}

Table CrossGroups {
  Id integer [pk, increment]
  ProjectId integer [not null, ref: > Projects.Id]
  Name text [not null]

  indexes {
    (ProjectId, Id) [unique]
    (ProjectId, Name) [unique]
  }
}

Table CrossGroupMembers {
  ProjectId integer [not null]
  CrossGroupId integer [not null]
  CourseId integer [not null]
  MemberOrder integer [not null]

  indexes {
    (ProjectId, CrossGroupId, CourseId) [pk]
    (ProjectId, CrossGroupId, MemberOrder) [unique]
  }
}

Table RetakeScenarios {
  ProjectId integer [not null]
  CurrentGrade integer [not null]
  RetakeCourseId integer [not null]

  indexes { (ProjectId, CurrentGrade, RetakeCourseId) [pk] }
}

Table Timetables {
  Id integer [pk, increment]
  ProjectId integer [not null, ref: > Projects.Id]
  Name text [not null]
  CreatedAt text [not null, note: 'UTC ISO-8601']
  UpdatedAt text [not null, note: 'UTC ISO-8601']
  AssignmentsJson text [not null]
  SnapshotJson text [not null]
  LunchPeriodsJson text [not null, default: '{}']

  indexes { (ProjectId, Name) [unique] }
}

Table TimetableManualCrossLinks {
  Id integer [pk, increment]
  TimetableId integer [not null, ref: > Timetables.Id]
  PairKey text [not null]
  SourceAssignmentId text [not null]
  TargetAssignmentId text [not null]
  PolicyType text [not null, default: 'HC11_ONLY_EXCEPTION', note: 'CHECK: HC11_ONLY_EXCEPTION']

  indexes { (TimetableId, PairKey) [unique] }
}

Ref: CourseSections.(ProjectId, CourseId) > Courses.(ProjectId, Id)
Ref: CourseBlocks.(ProjectId, CourseSectionId) > CourseSections.(ProjectId, Id)
Ref: CourseSectionProfessors.(ProjectId, CourseSectionId) > CourseSections.(ProjectId, Id)
Ref: CourseSectionProfessors.(ProjectId, ProfessorId) > Professors.(ProjectId, Id)
Ref: CourseRoomConstraints.(ProjectId, CourseSectionId) > CourseSections.(ProjectId, Id)
Ref: CourseRoomConstraints.(ProjectId, RoomId) > Rooms.(ProjectId, Id)
Ref: FixedCourseSlots.(ProjectId, CourseBlockId) > CourseBlocks.(ProjectId, Id)
Ref: CrossGroupMembers.(ProjectId, CrossGroupId) > CrossGroups.(ProjectId, Id)
Ref: CrossGroupMembers.(ProjectId, CourseId) > Courses.(ProjectId, Id)
Ref: RetakeScenarios.(ProjectId, RetakeCourseId) > Courses.(ProjectId, Id)
```

## 프로젝트 생성과 전체 복제 계약

새 프로젝트 생성은 반드시 하나의 SQLite 트랜잭션이다. 실패하면 프로젝트를 포함한
어떤 행도 남기지 않는다.

### 새로 시작

학기와 이름을 만들고 기본 `ProjectSettings` 행만 만든다.

### Excel에서 시작

Excel을 읽어 6~14번 입력 테이블과 `ProjectSettings`를 한 트랜잭션으로 만든다.
기존 다른 프로젝트 행은 절대 삭제하거나 교체하지 않는다.

### 저장 시간표 전체 복제

복제 범위는 **선택한 저장 시간표에 속한 모든 상태**다.

1. 원본 `SnapshotJson`으로 새 DRAFT 프로젝트와 3~14번의 새 입력 행을 만든다.
2. 모든 새 프로젝트 행에는 새 ID를 부여하고, 교과목→분반→블록→관계의 FK와
   스냅샷 내부 참조를 같은 매핑으로 다시 연결한다.
3. 선택한 원본 시간표의 배정, 점심 결과, 수동 Cross를 새 `Timetables` 및
   `TimetableManualCrossLinks` 행으로 복제한다. `AssignmentId`는 새 시간표 안에서
   유지하고 모든 링크가 이를 그대로 참조한다.
4. 원본 프로젝트와 원본 시간표는 수정하지 않는다. 사용자는 복제 항목을 선택하지
   않는다.

이 계약에서 “전체”는 선택한 저장 시간표의 입력·배정·점심·수동 Cross를 뜻한다.
원본 프로젝트의 다른 저장 시간표는 복제하지 않는다.

## 현재 구현에서의 전환 규칙

현재 `Shared` 코드에는 전역 레거시 테이블, `ProjectCourses` 계열의 중간 정규화
테이블, 교수 선호/비선호, 강의실 시간별 사용 가능 상태, 자동 편성 실행·후보
저장 테이블이 함께 있다. 최종 16개 테이블로 전환할 때 다음을 지킨다.

1. 기존 전역 데이터는 하나의 `Migrated legacy workspace` 프로젝트로 옮긴다.
2. 기존 `Courses`의 교과목 기본 ID와 분반 번호를 `Courses`와 `CourseSections`로
   분리하고, `BlockStructureJson`·`FixedSlotsJson`·공동 담당 교수·강의실 제약을
   각 목표 테이블로 확장한다.
3. 기존 저장 시간표는 입력 스냅샷, 배정, 점심 결과, 수동 Cross를 모두 검증한 뒤
   새 `Timetables` 형식으로 옮긴다. 스냅샷 없는 레거시 시간표는 자동 변환하지
   않고 명확한 오류로 표시한다.
4. `ProfessorTimePreferences`의 `PREFERRED`/`DISCOURAGED`와
   `RoomAvailability`는 최종 16개 테이블에 대응하지 않는다. 이 기능을 계속
   제공하려면 별도 테이블을 추가해야 한다. 추가하지 않는다면 전환 전에 UI와
   Solver에서 기능을 제거하고, 기존 값은 버리지 않은 원본 백업에 보존한다.
5. 자동 편성 실행·후보·버전 테이블은 이 최종 범위에서 새로 쓰지 않는다. 기존
   저장 데이터의 삭제 여부는 별도 데이터 정리 작업으로 분리한다.

## 구현 순서와 검증

1. 목표 스키마와 저장 DTO를 먼저 만든다.
   - SQLite 연결마다 외래 키를 활성화한다.
   - 복합 FK, CHECK, 부분 고유 인덱스, 필요한 인덱스를 스키마 계약 테스트로
     검증한다.

2. 버전 기반 마이그레이션을 만든다.
   - 원본 DB 백업 → 임시 DB 전환 → `foreign_key_check`와 `integrity_check` →
     원자적 교체 순서로 실행한다.
   - 실패 시 원본 DB는 그대로 남아야 한다.

3. 프로젝트별 저장소와 Solver 변환기를 전환한다.
   - 모든 읽기·쓰기는 명시적 `ProjectId`를 받는다.
   - 기존 전역 `SaveAll()`처럼 다른 프로젝트 데이터를 지우는 동작은 제거한다.
   - 목표 테이블을 기존 Solver가 읽는 `AppData` 스냅샷으로 변환해 결과 동등성을
     확인한다.

4. 저장·복제·수동 편집을 전환한다.
   - 저장 시간표 표시와 편집은 항상 해당 시간표의 `SnapshotJson`을 사용한다.
   - 복제 후 새 프로젝트와 복제 시간표를 다시 열어 배정·점심·수동 Cross가
     모두 동일하게 보이는지 검증한다.

5. 다음 테스트를 통과해야 한다.
   - 두 프로젝트에 같은 코드·이름을 넣어도 서로 보이지 않는 프로젝트 격리
   - PRIMARY 0명/2명, 고정·불가 강의실 충돌, 잘못된 블록 합계의 저장 거부
   - 복수 `FIXED_REQUIRED` 강의실의 동시 점유 Solver 테스트
   - 스냅샷 버전 호환·거부, 수동 Cross AssignmentId 복원 테스트
   - Excel 시작, 저장 시간표 전체 복제, 마이그레이션 중단·복구 테스트

## 완료 기준

- 교수 허용 강의실 테이블 없이도 현재 합의한 시간표 입력과 Solver 규칙이
  손실 없이 동작한다.
- 프로젝트 간 데이터 누출이나 전역 일괄 삭제가 없다.
- 저장 시간표는 입력 변경 후에도 당시 모습으로 열리고, 전체 복제본은 원본과
  독립적으로 편집할 수 있다.
- 마이그레이션 실패는 기존 사용자 DB를 손상시키지 않는다.
