# 현재 확정 정책

기준일은 2026-10-05이며, 기준 커밋은 Git `1e1f9c7`이다. 여기에 현재 작업 트리에서 검증된 변경을 반영했다. 이 문서는 제품 규칙의 기준 목록이다.

- **현행 계약:** 현재 작업에서 유지할 규칙
- **후속 동작 계약:** 사용자가 방향을 정했지만 현재 구현과 다른 동작

U-05는 사용자가 현재 미커밋 코드 기준으로 정했다.

### 근거 구분

`docs/final-project-scoped-timetable-schema-plan.md`는 이전 16개 테이블 설계 기록이다. 현재 구조를 유지하기로 결정했으므로 더 이상 전환 목표가 아니다. `docs/implementation/archive/`에는 완료된 작업 기록이 있다. 여기서는 코드와 테스트를 대조해 현행 동작을 확인했다.

과거 계획이나 코드 동작 하나만으로 새 정책을 확정하지 않는다. 정책을 바꿀 때는 사용자의 명시적인 요청에 따라 정책 ID와 근거도 함께 갱신한다.
## 현행 계약

### PRJ-01 · 프로젝트 입력·저장 시간표·편성 실행

- **규칙:** 모든 자료는 프로젝트별로 분리한다. 한 프로젝트의 변경·삭제가 다른 프로젝트 자료를 바꾸지 않는다.
- **예외·경계:** 이전 자료용 `legacy-workspace`는 마이그레이션 경로에 남아 있다.
- **근거:** `docs/final-project-scoped-timetable-schema-plan.md`; `tests/TimetableScheduler.Data.Tests/FinalAuditRegressionTests.cs`; `tests/TimetableScheduler.Data.Tests/ProjectLifecycleTests.cs`

### PRJ-02 · 프로젝트 생성·수정

- **규칙:** 프로젝트는 학년도와 학기 정보를 가진다. 빈 프로젝트·복제 프로젝트·Excel 프로젝트는 선택한 학기를 유지한다.
- **예외·경계:** 한 학기에 여러 프로젝트를 둘 수 있다.
- **근거:** `docs/implementation/archive/80-build-semester-project-library-and-home.md`; `tests/TimetableScheduler.Data.Tests/ProjectLifecycleTests.cs`; `tests/TimetableScheduler.Data.Tests/XlsxProjectImportTests.cs`

### PRJ-03 · 프로젝트 이름

- **규칙:** 학기와 관계없이 모든 프로젝트 사이에서 이름 중복을 거부한다. 양끝 공백을 정리하고 대소문자를 구별하지 않는다. 기본 이름의 숫자 접미사는 저장 전에 제안한다. 새 프로젝트의 기본 제안명은 학년도·학기 변경을 따르며 사용자가 직접 수정한 이름은 보존한다.
- **예외·경계:** 이전 16개 테이블 계획의 학기별 유일성은 적용하지 않는다.
- **근거:** 사용자 결정(2026-10-05, U-01 및 U-03); 사용자 구현 요청(2026-10-06, 프로젝트 제안명 연동); `docs/implementation/archive/121-suggest-project-names-and-restore-finalized-collection.md`; `tests/TimetableScheduler.Data.Tests/ProjectLifecycleTests.cs`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `TimetableScheduler/Views/Pages/NewProjectSetupPage.xaml.cs`

### DB-01 · SQLite 저장 구조

- **규칙:** 현재 앱의 프로젝트별 테이블 구조를 유지한다. 이전에 제안된 16개 테이블 구조로 재편하지 않으며, 기존 실행·후보·버전 테이블과 자료를 그 전환을 이유로 삭제하지 않는다.
- **예외·경계:** U-02의 교수 시간 상태 변환은 이미 별도로 결정한 변경이다. 이후 저장 구조 변경은 사용자의 명시적인 요청에 따른다.
- **근거:** 사용자 결정(2026-10-05, U-03); `docs/database/current-sqlite-schema.dbml`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `docs/final-project-scoped-timetable-schema-plan.md`

### DB-02 · 로컬 DB 파일 위치

- **규칙:** 모든 프로젝트를 담는 하나의 `timetable.db`를 `%LocalAppData%\TimetableScheduler`에 저장한다.
- **예외·경계:** 새 위치에 DB가 없을 때만 실행 파일 옆 `data` 폴더의 기존 DB를 우선 복사하고, 없으면 이전 `문서\TIMETABLE AI`의 DB를 복사한다. 새 위치의 DB는 덮어쓰지 않으며, 기존 파일은 복구용으로 남긴다. 프로젝트 한 개씩 내보내고 복원하는 BAK-01 동작은 유지한다.
- **근거:** 사용자 요청(2026-10-05, `%LocalAppData%`로 DB 이동 및 여러 프로젝트 보존); `Shared/TimetableScheduler.Data/LocalDatabaseFile.cs`; `TimetableScheduler/Services/SchedulerAppContext.cs`; `tests/TimetableScheduler.Data.Tests/LocalDatabaseFileTests.cs`

### INP-01 · 교수 시간 입력·저장·편성·점수

- **규칙:** 교수 시간 상태는 가능/불가 두 가지다. 교수 불가시간은 프로젝트 공통값으로 관리하며 저장 시간표마다 독립적으로 변경하지 않는다. 불가 시간에는 자동 배정하지 않으며 저장 시간표 검증에서도 오류로 표시한다. 교수 선호·회피 점수는 계산하지 않는다.
- **예외·경계:** 이전 DB의 선호·회피 값은 마이그레이션 시 가능으로 변환한다. 각 저장 시간표에는 당시 교수 불가시간도 입력 사본으로 남는다. 과거 스키마 정의는 이전 DB를 읽기 위해 남는다. SC01의 월요일 오전·금요일 오후 배치 점수는 별도 규칙이다. 검증에서 당시 사본과 현재 공통값을 구분하는 방식은 U-07에 남긴다.
- **근거:** 사용자 결정(2026-10-05, U-02 및 프로젝트 공통값); `Shared/TimetableScheduler.Data/ProjectInputRecords.cs`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `Shared/TimetableScheduler.Solver/SoftConstraints.cs`; `Shared/TimetableScheduler.Scoring/SolutionScoring.cs`; `tests/TimetableScheduler.Data.Tests/ProjectMigrationTests.cs`

### INP-02 · 강의실 입력·가용시간·저장

- **규칙:** 강의실 관리의 고급 설정에서 요일·교시별 가용시간을 관리한다. 기본값은 모든 시간 가용이며 불가로 지정한 시간에는 자동 배정하지 않고 시간표 검증에서 오류로 표시한다. 수용 인원, 중복, 수업의 고정·불가 강의실 조건은 유지한다. 강의실 유형과 수용 인원은 `기본 정보 저장`을 눌렀을 때 함께 저장한다.
- **예외·경계:** 수업별 불가 강의실은 시간대별 가용성과 별개다. 기존 강의실과 이전 DB에는 불가시간이 없으며, 고정시간에 가용 강의실이 없거나 과목의 가능 시간칸이 부족하면 생성 전에 오류를 표시한다.
- **근거:** 사용자 변경 요청(2026-10-08, 강의실 고급 설정의 가용시간과 자동생성 적용); 사용자 변경 요청(2026-10-08, 실습실 선택 후 기본 정보 저장); `docs/implementation/archive/302-room-availability.md`; `Shared/TimetableScheduler.Solver/BasicHcs.cs`; `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `TimetableScheduler/Views/Pages/RoomManagementPage.xaml.cs`

### INP-03 · 교수 가능·불가 시간 정보 누락

- **규칙:** 교수별 가능·불가 시간 정보가 입력되지 않으면 프로젝트 준비 상태에서 경고로 표시한다. 이 항목은 오류로 분류하지 않는다.
- **예외·경계:** 해당 교수의 시간 정보를 저장하면 이 경고는 해소된다.
- **근거:** 사용자 요청(2026-10-05, 교수 시간 정보 누락 경고 정책 추가); `Shared/TimetableScheduler.ViewModel/ProjectInputReadinessValidator.cs`; `TimetableScheduler/Services/SchedulerDisplayModels.cs`; `tests/TimetableScheduler.Data.Tests/ProjectInputReadinessValidatorTests.cs`

### INP-04 · 분반별 대표교수 기본값

- **규칙:** 대표교수를 선택하면 교수가 비어 있거나 이전 대표교수를 따르던 다른 분반에도 같은 교수를 지정한다. 고급 기능에서 첫 번째 분반의 교수는 대표교수로 고정하고, 두 번째 이후 분반의 교수는 별도로 변경할 수 있다.
- **예외·경계:** 고급 기능에서 별도로 지정한 분반 교수는 대표교수를 바꿔도 유지한다. 학교 고정 과목의 교수 편집 제한은 유지한다.
- **근거:** 사용자 요청(2026-10-06, 2개 분반의 대표교수 자동 입력과 고급 기능의 두 번째 교수 변경); `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`; `TimetableScheduler/Views/Pages/CourseManagementPage.xaml.cs`; `tests/TimetableScheduler.Data.Tests/CourseGroupProfessorTests.cs`

### INP-05 · 교수 비활성화

- **규칙:** 교수는 활성·비활성 상태를 프로젝트별로 저장한다. 비활성화하면 현재 프로젝트 교과목의 담당 교수와 팀티칭 연결에서 해당 교수를 즉시 제거하고, 새 교과목 배정과 자동 편성 입력에서 제외한다. 다시 활성화해도 제거된 교과목 연결은 자동 복원하지 않는다.
- **예외·경계:** 이미 저장된 시간표의 당시 입력 자료와 배정 기록은 변경하지 않는다. 비활성 교수는 교수 관리 목록에 남아 다시 활성화하거나 삭제할 수 있다.
- **근거:** 사용자 결정(2026-10-06, 비활성화 시 기존 담당·팀티칭 연결 해제); `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `TimetableScheduler/Views/Pages/ProfessorManagementPage.xaml.cs`; `tests/TimetableScheduler.Data.Tests/ProjectInputReadinessValidatorTests.cs`

### INP-06 · 교과목 불가 강의실의 유형 규칙

- **규칙:** 교과목에 고정 강의실을 하나 이상 선택하면 불가 강의실 선택을 모두 지우고 비활성화한다. 고정 강의실 선택을 모두 해제하면 불가 강의실을 다시 설정할 수 있다. 불가 강의실의 `실습실`·`비실습실` 빠른 선택은 강의실 유형이나 목록이 바뀌어도 자동 반영한다.
- **예외·경계:** 유형 규칙을 적용한 뒤 개별 강의실 체크를 바꾸면 직접 선택으로 전환한다. 기존에 직접 선택한 강의실 목록은 유형 변경만으로 바꾸지 않는다. 저장된 과거 시간표의 당시 입력은 소급 변경하지 않는다.
- **근거:** 사용자 요청 및 개별 수정 방식 결정(2026-10-06); `Shared/TimetableScheduler.Domain/Course.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `TimetableScheduler/Views/Pages/CourseManagementPage.xaml.cs`; `tests/TimetableScheduler.Data.Tests/RoomExclusionRuleTests.cs`

### SCH-01 · 자동 편성

- **규칙:** 강의실·교수 시간 중복, 교수 불가 시간, 강의실 불가 시간, 점심, 고정 시간, 고정·불가 강의실을 편성 제약으로 적용한다.
- **예외·경계:** 수동 편집에서 고정시간 과목을 옮기려면 MAN-03에 따라 먼저 고정을 해제한다. 저장 검증은 MAN-01의 오류·경고 구분을 따른다.
- **근거:** 사용자 변경 요청(2026-10-08, 강의실 가용시간을 자동생성에 적용); `Shared/TimetableScheduler.ViewModel/SchedulingRuleCatalog.cs`; `Shared/TimetableScheduler.Solver/ModelBuilder.cs`

### SCH-05 · 자동 Cross 입력·생성

- **규칙:** Cross 그룹은 서로 다른 과목 정확히 두 개로 구성한다. 수동 등록에서는 같은 학년의 과목이며 각 과목의 분반이 2개 이상이어야 하고, 분반 수·시수·블록 구조가 같아야 한다. 두 과목의 분반 전체에서 같은 교수(공동 담당 포함) 또는 같은 고정 강의실을 쓰면 등록할 수 없다. 생성 전에도 두 과목인지 검증한다.
- **예외·경계:** 저장 구조가 두 개 초과를 표현할 수 있어도 제품 규칙상 허용하지 않는다.
- **근거:** 사용자 결정(2026-10-05, U-06), 사용자 요청(2026-10-08, 같은 교수·강의실 및 분반 수 조건 안내); `Shared/TimetableScheduler.ViewModel/ManualCrossManager.cs`; `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml`; `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `tests/TimetableScheduler.Data.Tests/ManualCrossManagerTests.cs`

### SCH-06 · 자동 편성 최적화 목표

- **규칙:** 교수 요일 집중(SC02)은 대상 교수의 수업 요일을 주 3일 이내로 모으는 선호이고, 분할 수업 간격(SC03)은 같은 과목의 분할 수업을 하루 건너 배치하는 선호다. 두 목표는 서로 다른 대상을 평가한다.
- **예외·경계:** 둘 다 우선순위를 주는 목표이며 저장·확정을 막는 오류 규칙은 아니다. SC02는 고정 수업을 제외한 주 담당 과목이 2개 이상인 교수, SC03은 블록이 2개 이상인 과목을 대상으로 한다.
- **근거:** 사용자 정정(2026-10-05, 두 목표의 의미 구분); `Shared/TimetableScheduler.ViewModel/SchedulingRuleCatalog.cs`; `Shared/TimetableScheduler.Scoring/SolutionScoring.cs`; `Shared/TimetableScheduler.Solver/SoftConstraints.cs`; `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml`

### SCH-02 · 복수 고정 강의실

- **규칙:** 수업에 고정 강의실이 여러 개면 그 시간에 모두 점유한다. 불가 강의실은 사용할 수 없다.
- **예외·경계:** 고정 강의실이 없으면 편성기가 하나를 고른다.
- **근거:** `docs/final-project-scoped-timetable-schema-plan.md`; `Shared/TimetableScheduler.Solver/ModelBuilder.cs`; `Shared/TimetableScheduler.Solver/BlockHcs.cs`

### SCH-03 · 점심시간

- **규칙:** 정책은 점심 없음, 4교시 제외, 5교시 제외, 요일마다 4·5교시 중 하나 제외를 표현한다. 유동 점심에서 실제 선택된 교시는 시간표와 함께 저장한다.
- **예외·경계:** 고정 점심은 정책으로 교시를 결정한다.
- **근거:** `Shared/TimetableScheduler.Domain/SchedulePolicy.cs`; `tests/TimetableScheduler.Data.Tests/SqliteRepositorySavedTimetableTests.cs`

### SCH-04 · 자동 편성 결과

- **규칙:** 새 자동 편성은 현재 프로젝트의 교과목·교수·강의실·Cross 등 최신 입력을 사용한다. 이전 저장 시간표를 편집하면서 불러온 당시 입력이나 이전 실행 후보를 새 실행 결과로 표시하지 않는다. 실행·후보와 저장 시간표를 구별한다. 후보를 명시적으로 저장할 때 시간표와 첫 버전을 만들고, 같은 후보의 재저장은 중복 생성하지 않는다.
- **예외·경계:** 다른 후보는 각각 저장 가능하다. 입력과 조건이 같은 경우 다시 계산한 배치가 과거 배치와 같을 수 있다. 실행·후보·버전 자료는 DB-01에 따라 현재 구조에 남긴다.
- **근거:** 사용자 오류 보고 및 기대 동작(2026-10-06, Cross 해제 후 새 자동 편성에 이전 시간표가 재등장); `TimetableScheduler/Services/SchedulerAppContext.cs`; `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml.cs`; `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`; `tests/TimetableScheduler.Data.Tests/ProjectSessionRegressionTests.cs`; `docs/implementation/archive/68-persist-auto-scheduling-runs-and-candidates.md`; `tests/TimetableScheduler.Data.Tests/SchedulingRunPersistenceTests.cs`

### MAN-01 · 수동 편집 저장

- **규칙:** 저장 전에 검증하며 오류가 있으면 저장 및 새 버전 생성을 거부한다. 학년 허용 시간대 이탈과 2시간 블록의 주야간 경계(9~10교시) 횡단은 경고로 표시하고 저장·확정을 허용한다. 고정시간 과목의 수동 이동은 MAN-03의 고정 해제가 선행되어야 한다.
- **예외·경계:** 기존 저장본에 남아 있는 고정시간 이탈은 경고로 처리한다. 허용 시간대 이탈로 생긴 블록 시작 위반도 경고다. 고정 수업 누락, 점심·강의실·교수 중복, 교수 불가시간 등은 계속 오류다.
- **근거:** 사용자 결정(2026-10-05, U-05 및 주야간 경계 횡단 허용); 사용자 결정(2026-10-05, 수동 이동 전 고정 해제); `docs/implementation/archive/254-allow-intentional-time-placement-deviations.md`; `docs/implementation/archive/259-allow-day-night-crossing-manual-block.md`; `Shared/TimetableScheduler.ViewModel/TimetableValidator.cs`; `tests/TimetableScheduler.Data.Tests/ValidationPersistenceRegressionTests.cs`

### MAN-02 · 수동 편집 배치 안내

- **규칙:** 블록을 선택하거나 끌 때 일반 이동 가능 위치는 초록 오버레이, 강의실·교수 중복이나 교수 불가시간이 예상되는 위치와 배치 불가 위치는 빨간 오버레이로 표시한다. 여러 교시 블록은 포함된 모든 교시를 확인한다.
- **예외·경계:** 중복·교수 불가시간 예상 위치는 이동 자체는 가능하지만 MAN-01에 따라 오류를 해결하기 전에는 저장·확정할 수 없다. 기존 블록에 상시 빨간색을 덧씌우지 않는다.
- **근거:** 사용자 정정(2026-10-05, 선택·드래그 위치 오버레이); 사용자 요청 및 정책 문서 변경 승인(2026-10-06, 교수 불가시간 빨간 오버레이); `docs/implementation/archive/222-color-room-professor-placement-overlays.md`; `docs/implementation/archive/284-show-professor-unavailability-in-manual-placement-overlay.md`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `TimetableScheduler/Controls/RealTimetableGrid.xaml.cs`; `tests/TimetableScheduler.Data.Tests/ManualPlacementOverlayTests.cs`

### MAN-03 · 수동 편집 고정시간 해제

- **규칙:** 고정시간 과목은 선택 후 `고정 해제`를 눌러야 수동으로 옮길 수 있다. 해제하면 선택한 시간표의 과목 자료에서 고정 여부와 고정 슬롯을 제거하며, 저장본을 다시 열어도 해제 상태를 유지한다.
- **예외·경계:** 프로젝트 원본의 고정시간 입력과 자동 편성 규칙은 바꾸지 않는다. 학교·학년 고정 블록은 이 해제 대상이 아니다. 해제와 이동은 실행 취소할 수 있다.
- **근거:** 사용자 결정(2026-10-05, 고정시간 설정도 저장본에서 제거); `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `TimetableScheduler/Views/Pages/ManualEditPage.xaml`; `tests/TimetableScheduler.Data.Tests/ManualFixedTimeUnlockTests.cs`

### MAN-04 · 수동 편집 위반 표시·블록 열기

- **규칙:** 수동 편집의 위반사항 버튼 오른쪽 위에 오류 건수를 빨간 고정 크기 배지로 겹쳐 표시한다. 건수 변화로 버튼이나 주변 도구 모음의 가로 크기가 바뀌지 않아야 한다. 보관함에 남은 블록도 각각 위반사항으로 세고 목록에 표시한다. 시간표 블록을 두 번 누르면 해당 블록 편집기를 연다.
- **예외·경계:** 배지에는 최대 `999+`로 표시하고 정확한 건수는 버튼 설명에 표시한다. 한 번 누르는 선택 동작은 유지한다. 보관함 블록이 모두 다시 배치되면 해당 위반사항은 사라진다.
- **근거:** 사용자 요청(2026-10-06, 위반 건수·보관함 위반·더블클릭 편집 및 고정 크기 겹침 배지); `TimetableScheduler/Views/Pages/ManualEditPage.xaml`; `TimetableScheduler/Views/Pages/ManualEditPage.xaml.cs`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`

### MAN-05 · 수동 편집 초기화

- **규칙:** 초기화는 현재 수동 편집을 시작할 때 불러온 시간표의 배정, 교과목·강의실 입력, 보관함 블록, 수동 교차 연결을 복원한다. 중간에 저장했더라도 초기화 기준은 바뀌지 않는다. 초기화 직전 상태는 실행 취소로 되돌릴 수 있다.
- **예외·경계:** 초기화만으로 저장본, 프로젝트 원본 입력, 다른 저장 시간표는 변경되지 않는다. 초기화 후 상태가 마지막 저장본과 다르면 저장 전 변경으로 취급한다.
- **근거:** 사용자 오류 보고 및 기대 동작(2026-10-06, 2026-10-08 수동 편집 시작 전으로 초기화 요청); `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `tests/TimetableScheduler.Data.Tests/ManualPlacementOverlayTests.cs`

### SAV-01 · 저장 시간표 조회·편집·복원

- **규칙:** 배정, 당시 입력 자료, 점심 결과, 수동 Cross 연결을 함께 보존한다. 조회와 편집은 저장된 입력 자료를 사용한다.
- **예외·경계:** 이전 형식의 빈 자료는 별도 호환 처리 대상이다.
- **근거:** `docs/final-project-scoped-timetable-schema-plan.md`; `tests/TimetableScheduler.Data.Tests/SqliteRepositorySavedTimetableTests.cs`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `TimetableScheduler/Views/Pages/TimetableViewerPage.xaml.cs`

### SAV-02 · 같은 프로젝트 내 시간표 복제

- **규칙:** 복제본은 별도 ID를 갖고 배정·수동 Cross 연결을 복사하며 원본과 독립적이다.
- **예외·경계:** 프로젝트 생성 시 복제 범위와는 다른 동작이다.
- **근거:** `docs/implementation/archive/115-clone-and-highlight-saved-timetables.md`; `tests/TimetableScheduler.Data.Tests/DStageRegressionTests.cs`

### SAV-03 · 저장 시간표 이름의 이모지 제한

- **규칙:** 저장 시간표 이름에는 이모지를 사용할 수 없다. 저장 시 이모지가 포함된 이름을 거부하며, 수동 편집의 다른 이름으로 저장 입력란에서도 이모지 입력을 막는다.
- **예외·경계:** 새 시간표 저장, 자동 편성 후보 저장, 기존 시간표 이름 변경에도 같은 저장 검사를 적용한다.
- **근거:** 사용자 요청(2026-10-05, 시간표 이름 이모지 제한 정책 추가); `docs/implementation/archive/119-finalized-name-marker.md`; `Shared/TimetableScheduler.ViewModel/TimetableNameValidator.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `TimetableScheduler/Views/Pages/ManualEditPage.xaml.cs`; `tests/TimetableScheduler.Data.Tests/ValidationPersistenceRegressionTests.cs`

### FIN-01 · 시간표 확정

- **규칙:** 프로젝트당 확정 시간표는 최대 하나다. 검증 오류가 있는 저장 시간표는 확정할 수 없고 확정 취소가 가능하다.
- **예외·경계:** 다른 시간표를 확정하려면 먼저 기존 확정을 취소한다.
- **근거:** `docs/implementation/archive/117-final-timetable-validation-and-confirmation.md`; `tests/TimetableScheduler.Data.Tests/ValidationPersistenceRegressionTests.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`

### FIN-02 · 확정·내보내기

- **규칙:** 별도의 승인·반려 및 사용자 권한 절차 없이 검증·확정·내보내기를 진행한다.
- **예외·경계:** 확정 시간표 모아보기는 별도 읽기 전용 문맥이다.
- **근거:** `docs/implementation/archive/105-remove-approval-feature.md`; `docs/implementation/archive/128-preserve-finalized-collection-export-state.md`; `docs/final-project-scoped-timetable-schema-plan.md`

### IMP-01 · Excel 입력 가져오기

- **규칙:** 해석·미리보기 후 오류가 없을 때만 적용한다. 적용은 선택 프로젝트의 입력을 한 거래로 교체하고 실패하면 이전 입력을 유지한다.
- **예외·경계:** 다른 프로젝트는 교체하지 않는다. 새 프로젝트 생성과 입력의 단일 거래는 목표 계약이다.
- **근거:** `docs/implementation/104-safe-import-project-info-rules-navigation.md`; `tests/TimetableScheduler.Data.Tests/XlsxProjectImportTests.cs`; `tests/TimetableScheduler.Data.Tests/FinalAuditRegressionTests.cs`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`

### BAK-01 · 백업·복원

- **규칙:** 백업 파일에는 선택 프로젝트와 관련 자료만 담는다. 복원 파일은 프로젝트 하나여야 하며 같은 ID의 프로젝트가 있으면 그 프로젝트만 교체하고, 없으면 프로젝트 하나를 추가한다. 다른 프로젝트와 앱 설정은 보존한다.
- **예외·경계:** 다른 ID가 같은 이름을 쓰거나 백업에 여러 프로젝트가 있으면 거부한다.
- **근거:** 사용자 요청(2026-10-05, 프로젝트 하나씩 백업·복원); `docs/implementation/archive/219-export-selected-project-backup.md`; `docs/implementation/archive/221-restore-single-project-backup.md`; `tests/TimetableScheduler.Data.Tests/ProjectBackupTests.cs`

### APP-01 · 앱 창 아이콘

- **규칙:** 실행 중인 창(작업 표시줄 버튼·제목 표시줄)의 아이콘은 Windows 모드를 따른다. 어두우면 흰색 `app-dark.ico`, 밝으면 기본 `app.ico`를 쓰고, 실행 중 모드가 바뀌면 재시작 없이 바뀐다. 앱 내부 테마 설정과는 무관하다.
- **예외·경계:** exe·바로가기·작업 표시줄 고정 아이콘은 빌드 시 포함된 `app.ico`로 고정된다. WinUI 앱만 적용하며 WPF 앱은 제외한다.
- **근거:** 사용자 요청(2026-10-05, OS 다크모드에서 흰색 앱 아이콘); `docs/implementation/archive/269-os-dark-mode-app-icon.md`; `TimetableScheduler/MainWindow.xaml.cs`

### APP-02 · 앱 라이선스 정보

- **규칙:** 앱 자체의 라이선스는 MIT이며, 저작권 표시는 2026년 엄태원·류승빈이다. 도움말 마지막 항목에 라이선스 정보와 원문 링크를 둔다. 배포 폴더에 앱 라이선스 전문을 포함한다.
- **예외·경계:** 함께 제공되는 Pretendard와 Wanted Sans 글꼴은 각각 SIL Open Font License 1.1을 따르며, 해당 고지와 전문을 별도로 포함한다. 출처와 권리 상태가 확인되지 않은 이미지 자산에 대한 권리 판단은 `docs/audits/visual-asset-license-audit.md`에 남아 있다.
- **근거:** 사용자 결정(2026-10-06, 앱 라이선스 MIT, 저작권자 엄태원·류승빈, 연도 2026); `LICENSE`; `TimetableScheduler/Views/Pages/HelpPage.xaml.cs`; `TimetableScheduler/Assets/Fonts/`


### UI-01 · 현재 앱 표시·입력 흐름

- **규칙:** 미완료 준비 항목은 연두색 느낌표, 완료 항목은 회색 체크로 표시한다. 사용자 편성 중단은 취소 상태이며 실제 입력·생성 문제만 집계한다. 정상 검증 결과는 문제 행으로 만들지 않는다. 화면 용어는 `수동 교차 과목`, `담당 교수`, `과거 시간표 모아보기`, `최적`, `1교시 제한`을 사용한다. 최소 창 크기는 1024×720이다.
- **예외·경계:** 내부 식별자, 편성 기본값과 규칙, 교수 배정 의미는 유지한다. Excel 끌어 놓기는 기존 미리보기·확인 절차를 시작한다. 현재 WinUI 앱에 적용한다.
- **근거:** 사용자 구현 요청(2026-10-06); `docs/implementation/archive/287-ui-and-scheduling-workflow-polish.md`; `TimetableScheduler/MainWindow.xaml.cs`; `TimetableScheduler/Views/Pages/AutoScheduleFailurePage.xaml.cs`

### UI-02 · 삭제 가능한 목록의 체크 선택

- **규칙:** 프로젝트·저장 시간표·교과목·교수·강의실·등록된 교차 과목 목록은 체크박스로 삭제 대상을 고른다. 하나 이상 체크했을 때만 선택 삭제 버튼을 활성화하며, 체크 수에 따라 버튼의 문구나 크기를 바꾸지 않는다. 행 클릭으로 상세 정보 조회를 유지한다. 교과목 편집의 불가 강의실 설정은 강의실 선택 아래의 접힌 영역에서 펼쳐 사용한다.
- **예외·경계:** 과거 시간표 모아보기는 읽기 전용이다. 프로젝트 복제 원본을 고르는 목록에서는 삭제 체크를 비활성화한다. 도움말·이력·검증 결과처럼 삭제 동작이 없는 목록에는 적용하지 않는다.
- **근거:** 사용자 결정(2026-10-06, 삭제 가능한 목록 전체의 체크 선택 및 불가 강의실 접기); 사용자 요청(2026-10-06, 체크 후 선택 삭제 버튼 크기 유지); `TimetableScheduler/Views/Pages/CourseManagementPage.xaml.cs`; `TimetableScheduler/Views/Pages/ProfessorManagementPage.xaml.cs`; `TimetableScheduler/Views/Pages/RoomManagementPage.xaml.cs`; `TimetableScheduler/Views/Pages/ProjectListPage.xaml.cs`; `TimetableScheduler/Views/Pages/SavedTimetablePage.xaml.cs`; `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml.cs`

### UI-03 · 전필 충돌 회피 문구

- **규칙:** 자동 편성 설정과 관련 위반·오류 표시에서 재수강 제약의 이름을 `학년별 전필 충돌 회피`로 표시한다. WinUI와 WPF의 사용자 화면에 적용한다.
- **예외·경계:** 제약 계산과 저장 형식, 내부 코드 식별자는 변경하지 않는다.
- **근거:** 사용자 요청 및 범위 지정(2026-10-06, 문구 순화·앱 전체); `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `wpf/TimetableScheduler.Wpf/Views/DataInputView.xaml`; `wpf/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`

### EXP-01 · Excel 시간표 인쇄·범례

- **규칙:** 시간표 시트의 학년 범례는 B열에서 시작한다. 각 시간표 시트는 A4 가로 방향 한 장에 맞춰 인쇄하며, 추가하거나 이름을 바꾼 학년 정의를 출력에 반영한다.
- **예외·경계:** 숨긴 데이터 시트의 가져오기 형식은 유지한다.
- **근거:** 사용자 구현 요청(2026-10-06); `Shared/TimetableScheduler.Data/FormattedTimetableExporter.cs`; `tests/TimetableScheduler.Data.Tests/FormattedTimetableExporterTests.cs`

## 입력·생성·저장 시간표 검증

입력값의 개별 저장, **생성 버튼을 누른 뒤의 입력 검사(IE)**, **생성 조건 검사(GE)**, **저장 시간표 검증**은 서로 다른 시점이다. IE와 GE에서 오류가 있으면 솔버를 시작하지 않는다. 아래 검사는 불가능이 분명한 사례를 미리 알려주지만, 전부 통과해도 솔버가 시간표를 반드시 찾는다는 보장은 없다.

### VAL-01 · 교과목 편집 저장

- **규칙:** 이름·시수와 블록 합·고정시간 개수 및 블록 형태·고정/불가 강의실 충돌·고정 점심시간 등 개별 입력 오류를 먼저 확인한다. 기존 수업과 고정시간이 겹치는 편집도 저장 단계에서 거부한다.
- **예외·경계:** 모든 프로젝트 전체 조합을 개별 저장 때 검사한다는 뜻은 아니다. 생성 직전 IE/GE 검사를 별도로 실행한다.
- **근거:** `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`; `wpf/TimetableScheduler.Tests/ViewModel/CourseGroupsTests.cs`

### VAL-02 · 생성 직전 입력 검사(IE)

- **규칙:** 과목·교수·강의실 이름과 참조, 담당 교수, 강의실 후보, 블록·고정시간·수업 가능 시간대, 고정 배치끼리의 학년·교수·강의실 충돌, Cross 입력, 미완료 편집을 검사한다. 오류가 있으면 생성을 시작하지 않는다.
- **예외·경계:** 시간표의 실제 해를 찾는 검사는 아니다.
- **근거:** `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`; `tests/TimetableScheduler.Data.Tests/TimetableDiagnosticsPolicyTests.cs`

### VAL-03 · 생성 조건 검사(GE)

- **규칙:** IE 통과 후 블록 배치 가능성, 고정시간과 교수 불가시간, 팀티칭 공통 가능 시간, Cross·재수강 제약, 학년별 용량 및 촘촘한 시간표의 배치 가능성을 검사한다. 오류가 있으면 솔버를 시작하지 않는다.
- **예외·경계:** 모든 조합을 사전에 판별하지는 않으며 솔버가 별도로 배정 가능 여부를 결정한다.
- **근거:** `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`

### VAL-04 · 학년별 교과목 과다

- **규칙:** 과목 개수 자체에 ‘30개 이상’ 제한을 두지 않는다. 학년별 주당 필요 시간칸에서 Cross로 동시에 배치할 수 있는 칸을 빼고, 점심 정책을 반영한 주간 시간칸을 넘으면 IE-038/GE-027 오류다.
- **예외·경계:** 예를 들어 학부 1학년 30과목이 각 1시간이면 개수만으로 오류가 아니지만, 각 2시간으로 필요 칸이 용량을 넘으면 오류다.
- **근거:** `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `tests/TimetableScheduler.Data.Tests/TimetableDiagnosticsPolicyTests.cs`

### VAL-05 · 고정시간 충돌

- **규칙:** 같은 학년 또는 같은 교수의 두 수업 고정시간이 겹치면 IE-016/017/018 오류이며, 강의실 후보가 모자라는 고정 배치도 IE-014 오류다.
- **예외·경계:** 학교 고정 수업 등 세부 예외는 해당 진단의 적용 범위에 따른다.
- **근거:** `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`; `tests/TimetableScheduler.Data.Tests/TimetableDiagnosticsPolicyTests.cs`

### VAL-06 · 교수 가능 시간 부족

- **규칙:** 수업 하나의 필요 시간보다 담당 교수의 가능 시간이 적으면 IE-024, 팀티칭 공통 가능 시간이 부족하면 IE-025다. 한 교수가 여러 수업을 맡고 각 수업은 가능해 보여도 총 필요 칸이 그 교수의 가능 시간칸을 넘으면 IE-044/GE-035 오류다.
- **예외·경계:** 가능 시간의 합이 충분해도 블록·강의실·다른 충돌로 실제 생성에 실패할 수 있다.
- **근거:** `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `tests/TimetableScheduler.Data.Tests/TimetableDiagnosticsPolicyTests.cs`

### VAL-07 · 점심시간 검사

- **규칙:** 점심 없음은 4·5교시를 점심 이유로 막지 않는다. 4교시 또는 5교시 고정 점심은 그 교시의 고정 수업을 IE-011/GE-002 오류로 막는다. 요일별 유동 점심은 같은 날 4·5교시를 모두 고정하면 IE-043/GE-034 오류다. 생성 결과의 선택 점심 교시에는 수업을 배치하지 않는다.
- **예외·경계:** 수동 편집에서 실제 점심 교시에 배치하면 별도의 시간표 검증 오류다.
- **근거:** `Shared/TimetableScheduler.Domain/SchedulePolicy.cs`; `Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs`; `Shared/TimetableScheduler.Solver/ConflictDetector.cs`; `tests/TimetableScheduler.Data.Tests/TimetableDiagnosticsPolicyTests.cs`; `wpf/TimetableScheduler.Tests/Solver/LunchPolicyTests.cs`

### VAL-08 · 저장 시간표 검증 보고서·확정

- **규칙:** 선택한 저장 시간표의 배정에 대해 오류·경고·대상·요일·교시·설명을 표시한다. 오류가 없으면 확정 가능 상태를 표시하며, 오류가 있으면 저장·확정·내보내기를 차단한다. 수동 편집 화면의 추가 검사 결과를 저장 시간표 검증 화면에 그대로 반복할 필요는 없으며, 사용자가 바꾼 입력을 원본 프로젝트 입력과 다르다는 이유만으로 오류로 취급하지 않는다.
- **예외·경계:** 경고는 MAN-01에 따라 차단하지 않는다. 교수·강의실 중복, 점심, 교수 불가시간 등 MAN-01의 저장 차단 오류는 유지한다. 검증 입력의 기준 시점은 U-07에서 결정한다.
- **근거:** 사용자 결정(2026-10-05, 수동 편집의 추가 검사 결과 재현 불필요); `TimetableScheduler/Views/Pages/ValidationReportPage.xaml.cs`; `Shared/TimetableScheduler.ViewModel/TimetableValidator.cs`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `TimetableScheduler/Views/Pages/ExportPage.xaml.cs`


## 확정된 후속 동작 계약 — 현행 구현과 구분

### TGT-04 · 새 프로젝트로 저장 시간표 복제

- **규칙:** 현재 테이블 구조를 유지하면서 사용자가 선택한 저장 시간표 한 개의 당시 입력·배정·점심·수동 Cross 연결을 새 프로젝트로 복제한다. 자동 편성 실행 이력과 원본의 다른 저장 시간표는 복제하지 않는다.
- **예외·경계:** 현재 앱의 프로젝트 전체 복제는 아직 이 계약과 다르다. 동일 프로젝트 안에서 시간표를 복제하는 SAV-02와 별개다.
- **근거:** 사용자 결정(2026-10-05, U-04 및 U-03); `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `tests/TimetableScheduler.Data.Tests/ProjectLifecycleTests.cs`

### TGT-05 · 시간표 저장·확정 분리

- **규칙:** 시간표 배정에 검증 오류가 있어도 저장과 새 버전 생성을 허용한다. 확정은 그 시점의 저장 시간표 입력과 프로젝트 공통 교수 불가시간을 기준으로 검증 오류가 없을 때만 허용한다.
- **예외·경계:** 경고는 MAN-01에 따라 확정을 막지 않는다. 검증 오류 허용은 이름 등 저장 형식 오류나 DB 기록 실패를 허용한다는 뜻이 아니다. 보관함에만 남은 미배치 블록의 보존 방식은 별도로 정해야 한다. 현행 MAN-01·VAL-08의 오류 시 저장 차단은 이 계약과 다르다.
- **근거:** 사용자 결정(2026-10-05, 저장·확정 분리 및 확정 당시 조건 적용); `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`; `TimetableScheduler/Views/Pages/ValidationReportPage.xaml.cs`

### TGT-06 · 확정 뒤 교수 불가시간 변경

- **규칙:** 확정 당시 오류 없이 통과한 시간표의 확정 기록은 이후 프로젝트 공통 교수 불가시간이 달라져도 유지한다. 확정 후의 변경을 확정 당시 검증 오류로 소급하지 않는다.
- **예외·경계:** 현재 운영 가능성에 관한 별도 안내 및 내보내기 처리는 U-07에 남긴다. 이전에 기록한 ‘현재 사용 불가 표시’는 이후 사용자 정정에 따라 확정 정책에서 제외한다.
- **근거:** 사용자 정정(2026-10-05, 확정 뒤 교수 불가시간 변경은 확정 오류로 보지 않음); `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `Shared/TimetableScheduler.Data/SqliteRepository.cs`; `TimetableScheduler/Views/Pages/ExportPage.xaml.cs`


## 미확정·충돌 — 확정 정책으로 해석하지 말 것

### U-07

- **확인할 내용:** 교수 불가시간의 프로젝트 공통 관리는 INP-01, 저장·확정 분리는 TGT-05, 확정 뒤 변경을 확정 당시 오류로 소급하지 않는 범위는 TGT-06에서 확정했다. 남은 결정은 확정 전 저장 시간표의 당시 입력과 현재 프로젝트 교수 불가시간을 검증·표시에서 어떻게 구분할지, 저장 당시 과목·교수가 현재 프로젝트에 없을 때 어떻게 알릴지, 확정 뒤 현재 운영 가능성 안내와 내보내기를 어떻게 처리할지이다. 현재 코드는 저장 당시 교수 불가시간과 현재 프로젝트 값을 함께 검사하지만 확정 시간표 모아보기에서는 현재 값 검사를 생략해 결과가 달라질 수 있다.
- **근거:** 사용자 결정 및 정정(2026-10-05, 교수 불가시간 프로젝트 공통값·저장/확정 분리·확정 당시 판정 유지); `Shared/TimetableScheduler.ViewModel/TimetableValidator.cs`; `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`; `TimetableScheduler/Views/Pages/ExportPage.xaml.cs`
