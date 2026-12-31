# 제약조건 기준 문서 — TIMETABLE AI 1.2.5

이 문서와 담당자용 PDF는 **배포 1.2.5 기준**입니다. 강의실 불가시간·종류별 제외, 교수 활성 상태와 선호 조건 선택을 반영했습니다.

기준은 프로그램 버전 **1.2.5**입니다. 현재 동작을 코드와 대조해 정리한 문서입니다. 오류·보관함 수업의 임시 저장과 동등한 수업 구성 처리는 반영했고, 실시간 오류 목록 확대는 이번 변경에서 제외했습니다. 이전 프로그램의 `hc_sc_설정값.md` 대신 현재 버전을 확인할 때 이 문서를 사용합니다.

담당자에게 전달할 제약 내용만 담은 문서는 [제약조건 안내 PDF](../output/pdf/TIMETABLE_AI_제약조건_안내.pdf)입니다.

**자동 생성의 강제 조건, 선호 조건, 수동 편집·저장·확정 검사는 서로 구분해야 합니다.** 자동 생성에서 지키는 조건이 수동 편집의 실시간 목록이나 저장 검사에 모두 똑같이 적용되는 것은 아닙니다.

## 1. 공통 시간과 입력값

| 항목 | 현재 값 |
|---|---|
| 요일 | 월~금, 5일. 내부 값은 월=0, 금=4 |
| 교시 | 1~13교시. 1교시 09:00~10:00, 13교시 21:00~22:00 |
| 학부 | 1~4학년, 기본 수업 시간대 1~9교시 |
| 대학원 | 내부 학년 값 5, 기본 수업 시간대 10~13교시 |
| 점심 설정 | 고려 안 함 / 4교시 / 5교시 / 요일별 4·5교시 중 하나. 기본값은 5교시 |
| 대학원 과목 시수 | 과목당 주 4시간 초과 입력을 차단 |
| 새 자동 편성 화면의 기본값 | 후보 3개, 전체 계산 제한 120초, SC-01~04 사용. 프로젝트에 저장한 설정이 있으면 달라질 수 있음 |

출처: [SchedulePeriods](../Shared/TimetableScheduler.Domain/SchedulePeriods.cs), [학년](../Shared/TimetableScheduler.Domain/AcademicLevels.cs), [점심 정책](../Shared/TimetableScheduler.Domain/SchedulePolicy.cs), [요일 상수](../Shared/TimetableScheduler.Solver/Constants.cs), [대학원 시간 정책](../Shared/TimetableScheduler.Solver/AcademicLevelTimePolicy.cs), [편성 화면 기본값](../Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs).

### 수업을 나누는 형태

명시적으로 입력한 수업 묶음의 합은 주당 시수와 같아야 하며, 허용 형태는 다음과 같습니다.

| 주당 시수 | 허용 형태 |
|---|---|
| 1 | `1` |
| 2 | `2` |
| 3 | `1+2`, `3` |
| 4 | `2+2`, `4` |
| 5 | `1+2+2`, `2+3` |
| 6 이상 | 시수 전체를 한 묶음으로 표시한 형태. 실제 허용 시간대에 들어가는지는 별도 검사 |

미지정이면 생성기는 주당 시수 전체를 한 묶음으로 취급합니다. **`1+2`와 `2+1`처럼 길이 구성은 같고 순서만 다른 입력은 동일하게 처리하며, 길이를 오름차순으로 보관합니다.** 입력·불러오기·크로스 비교에도 같은 기준을 적용합니다. 이미 저장된 수업의 요일·교시는 바꾸지 않습니다. 시간 고정 수업은 지정된 시간에 배치하므로 일반 수업의 묶음 배치 조건과 적용 범위가 다릅니다.

출처: [TimetableDiagnostics.IsAllowedBlockStructure](../Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs), [BlockHcs.AddHc06_BlockSplit](../Shared/TimetableScheduler.Solver/BlockHcs.cs).

### 2시간 수업의 시작 교시

현재는 홀수 교시나 미리 정한 몇 개 교시에만 시작하는 규칙이 아닙니다. 허용 시간대에서 **점심을 제외한 연속 2교시**이면 시작할 수 있습니다. 단, 9·10교시를 이어 쓰는 2시간 묶음은 허용하지 않습니다.

| 시간대·점심 | 가능한 시작 교시 |
|---|---|
| 학부, 점심 고려 안 함 | 1, 2, 3, 4, 5, 6, 7, 8 |
| 학부, 4교시 점심 | 1, 2, 5, 6, 7, 8 |
| 학부, 5교시 점심 | 1, 2, 3, 6, 7, 8 |
| 대학원 기본 야간 | 10, 11, 12 |

요일별 점심은 그날 선택한 4교시 또는 5교시에 맞춰 결정됩니다. 크로스에 속한 두 분반의 **1시간 묶음을 서로 짝짓는 규칙**은 아래 HC-19의 별도 조건이므로, 위의 일반 2시간 시작 규칙과 혼동하지 않습니다.

출처: [SchedulePolicyRules.PossibleBlockStarts](../Shared/TimetableScheduler.Domain/SchedulePolicy.cs), [HC-19](../Shared/TimetableScheduler.Solver/BlockHcs.cs), [현재 동작 테스트](../tests/TimetableScheduler.Data.Tests/Solver/ModelBuilderSmokeTests.cs).

## 2. 자동 생성에서 반드시 지키는 조건

활성 조건의 기준은 [ModelBuilder.Build](../Shared/TimetableScheduler.Solver/ModelBuilder.cs)에 실제로 등록된 호출입니다. 번호가 빠져 있다고 빠진 기능이 있다는 뜻은 아닙니다. 예전 번호가 남아 있는 것으로, **교수별 허용 강의실 HC-21은 활성 생성 조건에 없습니다.**

| 번호 | 조건 | 현재 적용 내용 | 구현 |
|---|---|---|---|
| HC-01 | 강의실 중복 금지 | 한 강의실을 같은 요일·교시에 두 수업이 함께 사용할 수 없음 | `BasicHcs.AddHc01_RoomSingle` |
| HC-02 | 교수 중복 금지 | 주 담당·팀티칭 교수 모두 같은 시간에 서로 다른 수업을 맡을 수 없음 | `BasicHcs.AddHc02_ProfSingle` |
| HC-03 | 교수 불가 시간 | 교수 정보와 프로젝트에 저장된 불가 시간을 합쳐 배치 금지. 팀티칭 교수도 포함 | `BasicHcs.AddHc03_ProfUnavailable` |
| HC-04 | 주당 시수 | 과목별 주당 시수만큼 정확히 배치. 여러 고정 강의실을 동시 사용해도 수업 시간은 한 번으로 계산 | `BasicHcs.AddHc04_Hours` |
| 별도 정원 검사 | 수강 인원·강의실 정원 | 인원이 양수일 때 적용. 일반 배치는 한 강의실 정원, 여러 고정 강의실은 정원 합계와 비교. 정원 0은 정원 미상으로 취급해 비교에서 제외되는 경우가 있으므로 실제 정원 입력 필요 | `BasicHcs.AddRoomCapacity` |
| HC-06 | 연속 배치 | 시간 비고정 수업은 묶음 길이만큼 연속 배치하고, 한 묶음은 같은 강의실에서 진행 | `BlockHcs.AddHc06_BlockSplit` |
| HC-08 | 같은 과목 분반 중복 금지 | 같은 기본 과목의 서로 다른 분반을 같은 시간에 놓을 수 없음 | `BasicHcs.AddHc08_SectionNoOverlap` |
| HC-11 | 같은 학년 중복 금지 | 같은 학년의 다른 과목끼리 겹칠 수 없음. 같은 크로스 묶음은 예외이며 교수·강의실 중복까지 허용하는 것은 아님 | `BasicHcs.AddHc11_GradeNoOverlap` |
| HC-12 | 점심 비우기 | 선택한 점심 교시에 수업 금지. 요일별 선택은 그날 전체 수업에 공통으로 4·5교시 중 하나를 비움 | `BasicHcs.AddHc12_Lunch` |
| HC-13 | 시간 고정 | 지정한 요일·교시에 반드시 수업. 시간 고정만으로 강의실까지 고정되지는 않음 | `BasicHcs.AddHc13_Fixed` |
| HC-14 | 고정·불가 강의실 | 과목의 고정 강의실 밖은 금지, 불가 강의실도 금지. 고정 강의실 여러 개는 그중 하나를 고르는 의미가 아니라 동시에 사용하는 의미 | `BlockHcs.AddHc14_FixedRooms`, `AddHc14_UnavailableRooms` |
| HC-15 | 두 분반 연달아 배치 | 정확히 2개 분반, 담당 교수 집합과 묶음 형태가 같고 둘 다 시간 비고정일 때, 3시간 묶음을 제외한 대응 묶음을 같은 날 앞뒤로 붙임. 가능한 인접 시작 조합이 전혀 없으면 이 추가 조건은 생략 | `BlockHcs.AddHc15_SectionBackToBack` |
| HC-16 | 자동 크로스 | 과목별 분반을 순서대로 정렬하고, 이웃 과목 사이에서 한 칸 순환한 분반끼리 같은 시간에 배치. 두 과목·두 분반이면 A1↔B2, A2↔B1. 묶인 과목들의 존재·시수·분반·묶음 형태도 사전 검사 | `GroupingHcs.AddHc16_Cross`, `TimetableDiagnostics` |
| HC-17 | 재수강생 고려 | 옵션을 켰을 때 적용. 재수강 과목의 분반 중 최소 하나는 현재 학년의 다른 전공필수 수업 전체와 겹치지 않아야 함 | `GroupingHcs.AddHc17_Retake` |
| HC-19 | 2시간 시작·크로스 1시간 짝 | 일반 2시간은 위의 연속 시간 규칙. 크로스 구성 과목 중 같은 과목의 분반이 정확히 2개이고 묶음 형태가 같으면, 대응하는 1시간 묶음끼리는 같은 날 짝지은 인접 교시에 배치. 고정 분반은 제외 | `BlockHcs.AddHc19_Len2StartPeriods` |
| HC-20 | 묶음별 다른 요일 | 한 시간 비고정 과목의 여러 묶음은 서로 다른 요일에 배치 | `BlockHcs.AddHc20_BlockDaysDistinct` |
| HC-22 | 과목별 강의실 통일 | 같은 기본 과목의 모든 분반·요일에 한 강의실을 사용. 해당 과목의 분반 중 하나라도 고정 강의실이 있으면 이 추가 통일 조건은 생략 | `BlockHcs.AddHc22_AutoCourseRoomConsistent` |
| HC-23 | 학부·대학원 시간대 | 학부는 주간, 대학원은 기본 야간. 계산된 야간 수용량이 부족한 경우에만 제한된 주간 배치 허용 | `BasicHcs.AddHc23_AcademicLevelTimeBands` |
| HC-24 | 학교·학년 공통 고정 시간 | 전체 또는 지정 학년의 시간 비고정 과목을 공통 고정 시간에 배치하지 않음. 개별 시간 고정 과목은 차단 대상에서 제외 | `BasicHcs.AddHc24_SchoolFixedTimeBlocks` |
| HC-25 | 강의실 불가시간 | 강의실별 월~금 1~13교시의 불가시간에 배치 금지. 고정 강의실도 동일 적용 | `BasicHcs.AddRoomUnavailable` |

구현 파일: [BasicHcs](../Shared/TimetableScheduler.Solver/BasicHcs.cs), [BlockHcs](../Shared/TimetableScheduler.Solver/BlockHcs.cs), [GroupingHcs](../Shared/TimetableScheduler.Solver/GroupingHcs.cs), [TimetableDiagnostics](../Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs).

### 대학원 주간 배치 예외의 수치

- 야간 기본 수용량은 **5일 × 4교시 = 20칸**입니다. 크로스로 함께 열리는 과목의 겹침은 계산에서 조정합니다.
- 야간 총 필요 칸이 20칸을 넘는 양과, 대학원 3시간 묶음이 5개를 넘는 경우의 초과 묶음 수 × 3 중 큰 값을 주간 허용 한도로 사용합니다. 대학원 크로스가 있으면 두 번째 보정은 적용하지 않습니다.
- 주간 예외가 켜져도 대학원 수업을 무제한 주간으로 옮길 수 없습니다. 생성기는 주간 수업 시간 합계를 위 한도 이하로 제한합니다.
- 학교 공통 고정 항목은 일반 수업을 생성하는 목록에서 분리하여 대상 학년의 시간을 막는 데 사용합니다. 대상 학년 0은 전체입니다.

출처: [AcademicLevelTimePolicy](../Shared/TimetableScheduler.Solver/AcademicLevelTimePolicy.cs), [SchoolFixedTimePolicy](../Shared/TimetableScheduler.Domain/SchoolFixedTimePolicy.cs), [HC-23·24](../Shared/TimetableScheduler.Solver/BasicHcs.cs).

### 재수강 옵션의 범위

재수강생 고려를 켜면 낮은 학년의 전공필수 과목을 상위 학년이 재수강하는 조합을 만들고, 수동 지정한 재수강 조건도 합칩니다. 끄면 생성기의 HC-17 조건을 적용하지 않습니다. 모든 분반을 충돌 없이 만드는 조건이 아니라 **수강 가능한 분반을 최소 하나 확보**하는 조건입니다.

출처: [DomainHelpers.DeriveAutoRetakes](../Shared/TimetableScheduler.Domain/DomainHelpers.cs), [DiverseSolver.EffectiveRetakes](../Shared/TimetableScheduler.Solver/DiverseSolver.cs), [GroupingHcs](../Shared/TimetableScheduler.Solver/GroupingHcs.cs).

## 3. 가능하면 맞추는 선호 조건

선호 조건은 위반 자체로 시간표를 불가능하게 만드는 기본 조건이 아닙니다. 선택한 조건을 **SC-01 → SC-02 → SC-03 → SC-04 순서**로 개선하고, 각 단계에서 찾은 벌점에 허용 여유를 더한 한도를 후속 단계와 후보 생성에 적용합니다. 시간 제한 때문에 각 단계가 항상 최적값을 증명하는 것은 아닙니다.

| 번호 | 목적 | 현재 수치·제외 대상 | 후속 단계의 추가 허용 벌점 |
|---|---|---|---|
| SC-01 | 특정 시간 회피 | 월 1~4교시, 금 6~9교시 배치를 줄임. 저장된 교수 선호·기피 시간이 있으면 함께 반영. 집계는 강의실별 배정 단위이므로 공동 강의실은 여러 번 반영될 수 있음 | 0 |
| SC-02 | 교수 출강 요일 집중 | 시간 비고정 담당 수업이 2개 이상인 교수에게 적용. 주 3일 초과 출강을 줄임. 팀티칭 추가 교수는 이 조건의 집계에서 제외하고 주 담당 교수만 계산 | 1 |
| SC-03 | 묶음 사이 요일 간격 | 같은 과목 묶음들의 요일 차이 2일이면 벌점 0, 1일이면 1, 0일·3일 이상이면 4. 같은 날 배치는 HC-20으로 별도 금지. 고정 수업은 생성기의 묶음 요일 변수 대상이 아님 | 0 |
| SC-04 | 1교시 부담 분산 | 교수별 1교시 수업이 주 2일을 넘는 양을 줄임. 시간 고정 과목 제외, 주 담당·팀티칭 교수 포함 | 0 |

교수 선호·기피 정보가 저장되어 있으면 SC-01 선택과 별개로 해당 선호 정보를 사용하는 경로도 있습니다. 현재 교수 입력 화면의 **불가 시간**은 이 선호와 달리 HC-03의 금지 조건입니다.

후보를 보여 줄 때의 점수는 별도로 계산하며 SC-01~04의 가중치와 지수는 현재 모두 1입니다. 점수 합계가 높은 후보부터 정렬합니다. 생성 중 벌점 최적화와 화면의 후보 점수는 같은 수치가 아닙니다.

출처: [SoftConstraints](../Shared/TimetableScheduler.Solver/SoftConstraints.cs), [DiverseSolver](../Shared/TimetableScheduler.Solver/DiverseSolver.cs), [SolutionScoring](../Shared/TimetableScheduler.Scoring/SolutionScoring.cs).

## 4. 생성 전에 확인하거나 실패 후 설명하는 항목

필수 입력, 시수·묶음 합계, 존재하는 교수·강의실, 고정 시간 충돌, 크로스 구성, 학년·교수의 시간 수용량 등을 [TimetableDiagnostics](../Shared/TimetableScheduler.Solver/TimetableDiagnostics.cs)에서 검사합니다. 아래는 1.2.2에서 보강한 대표 진단입니다.

| 번호 | 안내 내용 |
|---|---|
| GE-035 | 일반적인 생성 불가 메시지만으로 설명하기 어려울 때, 함께 배치할 수 없는 과목 묶음을 찾아 안내 |
| GE-036 | 담당 교수 모두 가능한 연속 시간이 없거나, 여러 묶음을 서로 다른 요일에 놓을 수 없음 |
| GE-037 | 수강 인원을 수용할 강의실 또는 고정 강의실 정원 합계가 부족 |
| GE-038 | 팀티칭까지 합친 교수 담당 시수가 가능한 시간 칸보다 많음 |
| GE-039 | 크로스로 동시에 열리는 과목을 같은 교수가 담당 |

GE-035의 추가 분석은 화면 제한 시간에 따라 10~30초를 배정합니다. 시간 안에 줄일 수 있는 범위까지만 좁히며, 항상 가장 작은 과목 조합을 보장하지 않습니다. 분석이 실패하거나 충분히 좁혀지지 않으면 기존 GE-025 안내를 유지할 수 있습니다. **시간 초과는 생성 불가능이 증명된 것과 다릅니다.**

출처: [InfeasibilityExplainer](../Shared/TimetableScheduler.Solver/InfeasibilityExplainer.cs), [DataInputViewModel](../Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs), [이번 버전 진단 테스트](../tests/TimetableScheduler.Data.Tests/FeatureAuditRegressionTests.cs).

## 5. 수동 편집·저장·확정의 현재 차이

| 단계 | 실제 동작 |
|---|---|
| 이동·자리 바꾸기·크로스·보관함 배치 | 고정 수업·시간 범위·겹침 등 동작별 검사를 적용. 같은 과목·분반의 다른 묶음 위에 중복 배치하는 동작은 차단 |
| 실시간 오류 목록 | 교수·강의실·분반·학년 중복, 교수 불가 시간, 고정 시간, 같은 날 중복, 시간대 위반 등을 표시. 일부 허용된 수동 예외는 걸러 냄 |
| 검증 실행 | 실시간 목록에 없는 점심·고정 강의실·불가 강의실·묶음 시작 위반을 포함. 재수강과 과목별 강의실 통일도 별도 검사 |
| 임시 저장 | 배치 규칙 오류·시수 누락·빈 시간표·보관함 수업이 남아 있어도 저장. 수업 정보·강의실·잘못된 요일/교시·배치 식별자 같은 참조가 깨진 내용은 계속 차단 |
| 다시 열기 | 저장한 배치와 보관함 수업을 함께 복원. 보관함의 수업 길이·교수·공동 강의실 정보도 유지. 시간표 복사·프로젝트 전달·입력 조건 수정 후 편집 복귀에도 포함 |
| 최종 확정 | 공유 검사에서 시수 충족·빈 시간표 검사까지 켬. 오류가 있으면 확정 차단. 한 프로젝트에는 확정 시간표 하나 |

임시 저장한 시간표는 편집·조회 화면에서 임시 저장 상태를 안내합니다. 확정했던 시간표를 오류나 미배치 수업이 남은 새 버전으로 저장하면 확정 상태를 해제합니다. 오류나 보관함 수업이 남아 있어도 경고를 확인한 뒤 Excel로 내보낼 수 있습니다. 미배치 수업은 Excel 시간표에 포함되지 않습니다.

수동 크로스는 해당 시간에 연결한 수업 사이의 **같은 학년 겹침**을 허용합니다. 교수·강의실 중복을 전부 허용하는 기능은 아닙니다. 1.2.2부터 실제 저장과 확정 검사도 저장된 수동 크로스 연결을 반영합니다.

검사는 기본적으로 시간표를 저장할 당시 함께 보관한 입력을 사용합니다. 프로젝트의 교과목 정보를 나중에 바꾸었다고 과거 시간표가 자동으로 새 입력 기준이 되는 것은 아닙니다. 프로젝트에 저장된 교수 불가 시간도 공유 검사의 추가 확인 대상입니다.

**코드 대조에서 확인한 제한:** 공유 저장·확정 검사인 `TimetableValidator`는 대학원 주간 예외를 허용하지 않는 값으로 `ConflictDetector`를 호출합니다. 따라서 자동 생성의 HC-23 주간 예외와 공유 저장 검사의 기준이 완전히 일치한다고 설명할 수 없습니다. 자동 생성의 모든 조건식을 저장·확정 때 다시 계산하는 구조도 아닙니다. 이 문서 작업에서는 동작을 변경하지 않았으며, 이러한 경로 차이의 실제 사례 점검은 별도 작업입니다.

출처: [ManualEditViewModel](../Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs)의 `ValidateBeforeSave`, `IsManualEditDisplayConflictType`, `IsFullValidationConflictType`, `OverlapsSameCourse`; [ConflictDetector](../Shared/TimetableScheduler.Solver/ConflictDetector.cs); [TimetableValidator](../Shared/TimetableScheduler.ViewModel/TimetableValidator.cs); [WorkspaceService](../Shared/TimetableScheduler.ViewModel/WorkspaceService.cs)의 `SaveTimetable`, `FinalizeSavedTimetable`.

## 6. 검토 항목 ①~④의 반영 결과

사용자 결정에 따라 ①·③·④를 반영했으며, ②는 현행 표시 범위를 유지했습니다.

| 항목 | 현재 동작 | 반영 상태 |
|---|---|---|
| ① 오류가 있는 작업 내용 저장 | 배치 규칙 오류가 있어도 임시 저장. 잘못된 참조는 차단하고, 최종 확정은 오류 해결 후 허용 | 반영 |
| ② 실시간 오류 목록 확대 | 점심·묶음 시작 교시·고정 강의실·불가 강의실 4종은 검증 실행에서 확인. 기존 실시간 목록은 유지 | 이번 변경 제외 |
| ③ 보관함에 남은 수업 저장 | 미배치 수업도 함께 보관하고 다시 열 때 보관함으로 복구. 남아 있으면 확정 차단 | 반영 |
| ④ 예전 `2+1` 입력 처리 | 수업 묶음의 순서를 정규화해 `1+2`와 동등하게 처리. 기존 실제 배치는 보존 | 반영 |

그 밖의 검증 버튼 중복, 초기화 이름, 강의실 상세 보기 위치, 첫 화면 배율, 실패 화면 중복 버튼, 운영 정보 재질문, 영어 오류 문구, 크로스 이름, 삭제된 고정 강의실 안내는 [기능 점검 보고서](reports/2026-12-12-feature-audit.md)의 3-2·3-3에 정리되어 있습니다.

## 7. 검증 근거와 유지 방법

- 조건 등록은 `ModelBuilder`, 수치는 `SchedulePolicy`·`AcademicLevelTimePolicy`·`SoftConstraints`, 저장 동작은 `TimetableValidator`·`WorkspaceService`와 대조했습니다.
- 관련 기존 테스트: [생성 조건](../tests/TimetableScheduler.Data.Tests/Solver/HcCoverageTests.cs), [점심 정책](../tests/TimetableScheduler.Data.Tests/Solver/LunchPolicyTests.cs), [수동 위반 판정](../tests/TimetableScheduler.Data.Tests/Solver/ConflictDetectorTests.cs), [1.2.2 수정 사항](../tests/TimetableScheduler.Data.Tests/FeatureAuditRegressionTests.cs).
- 조건을 변경하면 해당 코드·테스트와 이 문서를 함께 갱신하고, 문서 첫머리의 기준 버전도 수정합니다. 제안이 승인되기 전에는 현재 동작 표에 반영하지 않습니다.

## 8. 1.2.5 추가 조건과 편집 동작

- **강의실 불가시간(HC-25):** 강의실별 월~금 1~13교시의 불가시간을 지정합니다. 자동 생성·입력 진단·수동 편집·최종 검증에 반영하며, 해당 위반은 임시 저장할 수 있지만 최종 확정할 수 없습니다. 생성 전 강의실 시간 부족 진단은 IE-045 / GE-040입니다.
- **강의실 종류별 제외:** 과목에서 실습실 또는 일반 강의실 제외를 지정하면 강의실 추가·종류 변경에 맞춰 제외 목록을 갱신합니다. 직접 지정한 기존 불가 강의실 목록은 복사·불러오기 과정에서 보존합니다.
- **교수 활성 상태:** 비활성 교수는 새 편성 대상과 교수 선택 목록에서 제외합니다. 비활성화 전 연결 해제를 안내하며, 기존에 저장한 시간표의 교수 정보는 유지합니다.
- **기존 선호 조건 선택:** SC-01~04를 편성 규칙 관리에서 켜거나 끌 수 있으며 다음 자동 편성에 적용됩니다. 새로운 선호 조건을 추가한 것은 아닙니다.
- **편집 상태:** 보관함 수업을 위반 건수에 포함해 안내하고, 초기화는 편집 시작 상태로 돌아갑니다. 저장은 별도의 기준으로 추적하므로 중간에 저장한 뒤 초기화하면 저장되지 않은 변경으로 표시됩니다. 1.2.3의 임시 저장·보관함 복원·확정 차단은 유지합니다.

이 통합 작업은 1.2.3에서 제외했던 점심·시작 교시·고정/불가 강의실 위반 4종의 실시간 표시 범위를 확대하지 않습니다. 담당자용 PDF에도 추가된 필수 제약과 선호 조건 선택을 반영했습니다.

## 용어 정리

- **HC / 강제 조건:** 자동으로 시간표를 만들 때 반드시 만족해야 하는 규칙입니다.
- **SC / 선호 조건:** 가능한 시간표 중 더 나은 배치를 고르는 기준입니다. 규칙별 벌점으로 비교합니다.
- **묶음·블록:** 한 과목의 연속 수업 덩어리입니다. `1+2`는 1시간 수업과 2시간 연속 수업으로 나눈다는 뜻입니다.
- **팀티칭:** 한 과목을 여러 교수가 함께 맡는 것입니다. 교수 중복·불가 시간 검사는 모두에게 적용됩니다.
- **크로스:** 서로 다른 과목을 같은 시간에 열도록 지정하는 묶음입니다. 자동 편성 전 지정과 수동 편집의 연결은 적용 방식이 다릅니다.
- **임시 저장:** 오류나 미배치 수업을 남겨 두고 나중에 계속 작업하도록 보관하는 기능입니다. 최종 확정은 오류와 미배치 수업이 없는 상태에서 허용합니다.
