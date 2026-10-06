# 시각 자산 저작권·라이선스 감사

## 2026-10-06 후속 조치

앱의 MIT `LICENSE`와 Pretendard·Wanted Sans의 OFL 전문을 추가하고 WinUI 빌드 출력에 포함되는 것을 확인했다. 아래 본문은 2026-10-05 당시의 감사 기록이다. 앱 로고·일부 SVG·문서 이미지의 출처와 권리 상태는 여전히 확인이 필요하다.

- 감사 기준일: 2026-10-05
- 대상: `university-timetable-system` 저장소의 아이콘, SVG, FontIcon, 글꼴, 이미지 및 시각 요소
- 판정 범위: 저장소 증거와 공개된 1차 라이선스·공식 문서를 대조한 배포 준비도 검토
- 법적 성격: 증거 기반의 기술 감사 기록이며 법률 의견서나 권리 소유권 확정 판정은 아님

## 결론

**현재 증거만으로는 상용 배포를 승인할 수 없다.** 폰트 두 종류는 upstream에서 SIL Open Font License 1.1(OFL)로 배포되며 상용 프로그램에 포함하는 것이 허용되지만, 저장소의 배포 구성에서 적용 라이선스 문구가 실제로 동봉되는지 확인할 수 없다. 앱 로고·SVG·문서 스크린샷은 권리자, 원본 출처, 허가 또는 적용 라이선스를 확인할 자료가 저장소에 없다. 이 판단은 해당 자산이 불법이라는 뜻이 아니라, 배포 허가를 증명할 자료가 부족하다는 뜻이다.

`FontIcon`의 기본 글리프는 Windows에 설치된 시스템 글꼴로 화면에 표시되는 사용이다. 프로젝트가 Segoe 글꼴 파일을 추출하거나 함께 배포하는 정황은 발견하지 않았다. 이 사용은 SVG로 글리프 윤곽을 복제하거나 글꼴 파일 자체를 배포하는 경우와 구분해야 한다. Microsoft 문서는 `FontIcon`의 기본 글꼴 동작과 Segoe Fluent Icons 사용을 안내하며, Windows 글꼴 파일의 재배포·변환은 별도 제한한다고 설명한다. 문서 조사만으로 개별 최종 사용자 Windows 설치의 계약 조건까지 대체하는 것은 아니다.

## 핵심 판정 요약

| 자산군 | 위치 / 실제 사용 | 출처·라이선스 증거 | 상용 이용·표시·수정·재배포 판정 | 배포 위험 |
|---|---|---|---|---|
| Pretendard OTF 4종 | `TimetableScheduler/Assets/Fonts/`; XAML 글꼴 리소스이며 프로젝트 파일이 출력 폴더로 복사 | upstream `LICENSE`는 OFL 1.1. 로컬 `README.txt`는 전문이 동봉되지 않았다고 명시. OTF 내부에는 저작권자와 짧은 라이선스/URL 메타데이터가 있으나 파일별 upstream 버전·해시 연결은 없음 | 상용 앱에 번들 가능. 폰트 단독 판매 금지, 라이선스 및 저작권 고지 동봉, 수정본의 예약 글꼴 이름 조건과 OFL 유지 조건 확인 필요. 현재 배포 구성 증거만으로 조건 충족을 확인할 수 없음 | **높음 — 동봉 요건 미확인** |
| Wanted Sans SemiBold OTF | `TimetableScheduler/Assets/Fonts/WantedSans-SemiBold.otf`; 제목 글꼴이며 프로젝트 파일이 출력 폴더로 복사 | upstream `OFL.txt`는 OFL 1.1. 로컬 폰트 README는 Pretendard만 기록하여 Wanted Sans를 누락 | 상용 앱 번들 가능. 적용 OFL 고지·전문, 저작권, 파일 버전의 배포 동봉 증거가 없음. 수정본 여부도 upstream 해시 비교로 검증하지 않음 | **높음 — 문서·동봉 기록 누락** |
| Windows 기본 `FontIcon` 글리프 | WinUI XAML 및 C#에서 Private Use Area 코드포인트 사용. 여러 화면·사이드바·타이틀바 | Microsoft 공식 WinUI 문서에서 기본 `SymbolThemeFontFamily` 동작, Windows 11 Segoe Fluent Icons 및 구형 Windows 10 MDL2 대체를 설명 | Windows 시스템 글꼴로 화면 렌더링하는 사용. 저장소에 글꼴 바이너리 미포함. Microsoft 글꼴을 복사하거나 다른 형식으로 변환하지 않는 조건에서 상대적으로 낮은 위험. UI 렌더링에 저작자 표시가 필요하다는 근거는 찾지 못함 | **낮음~중간 — OS별 모양·대상 버전 확인** |
| `calendar.svg` | `TimetableScheduler/Assets/Icons/calendar.svg`; `AppSidebar.xaml`에서 표시 | 현재 대화에서 SVG 원시 도형으로 새로 작성됨. 저장소에서 제3자 URL·저작권 표시·라이선스 문서는 발견하지 못함 | 제3자 글꼴 윤곽을 추출한 파일은 아님. 다만 작성·권리 양도·프로젝트 라이선스 문서가 저장소에 없으므로 형식적 권리 증빙은 미완료 | **중간 — 제작 기록을 저장소에 고정할 것** |
| `check.svg`, `copy.svg`, `trash.svg` | `TimetableScheduler/Assets/Icons/`; `check.svg`와 `trash.svg`는 프로젝트 출력 복사 목록에 있음. `copy.svg`는 프로젝트 파일의 복사 목록에서 발견되지 않음. XAML/C#의 직접 사용 참조는 발견하지 못함 | Git 이력의 추가·수정자는 있지만 upstream, 원 저작자, 구매 기록, 퍼미시브 라이선스 또는 자체 제작 확인서는 없음. 정확한 출처 검색으로 원본을 특정하지 못함 | 실제 패키지에 들어가는지와 무관하게 저장소의 재배포 대상. 현재는 상용 사용·표시·수정·재배포 허용 여부를 판단할 증거가 없음 | **높음 — 권리 미확인** |
| 앱 아이콘·패키지 이미지 | `TimetableScheduler/Assets/app.ico`, `app-dark.ico`, MSIX 타일·시작 화면·스토어 PNG 7종. `app.png`는 저장소 보유 이미지지만 직접 참조되지 않음 | Git 작성자·커밋은 파일 변경 시점만 입증. `app.png` PNG 메타데이터의 `Software=Celsys Studio Tool`은 제작 도구 표기이며 저작자나 라이선스 증거가 아님. `app-dark.ico`는 현재 untracked이며 이력·원본 프로젝트·출처·허가 없음 | 이미지별 상용 사용, 파생, 재배포 권리를 확인할 수 없음. 변형된/다른 해상도 파일의 권리도 원본과 별도로 확인 필요 | **높음 — 권리 미확인** |
| WPF 실행 파일 아이콘 | `wpf/TimetableScheduler.Wpf/Assets/app.ico`; WPF 프로젝트의 실행 아이콘 및 창 아이콘 | 별도 Git blob과 커밋 기록. 원본 출처·작성 확인·라이선스 자료 없음. WinUI 아이콘과 시각적으로 비슷하더라도 동일한 저작물이라고 단정할 수 없음 | 상용 배포·수정·재배포 허용 여부 미확인 | **높음 — 권리 미확인** |
| 문서 스크린샷 | `docs/implementation/archive/07-wpf-unified-timetable-reference.png` | 저장소 커밋에 들어온 스크린샷이나 촬영자·UI 내 제3자 자료·재배포 권한 기록 없음 | 코드 실행 파일에 포함되는 자산은 아니지만 저장소·소스 배포본에 포함됨. 화면에 제3자 상표·개인정보·외부 자료가 있는지 포함해 권리 검토 미완료 | **중간 — 소스 배포 전 확인** |
| Cascadia Mono / Consolas | `Styles/Typography.xaml`에서 `Cascadia Mono`; WPF `ManualEditView.xaml`에서 `Consolas`. 글꼴 파일 자체는 미포함 | Cascadia upstream은 OFL 1.1; Windows 글꼴 재배포는 Microsoft 문서 적용 대상 | 저장소가 글꼴 파일을 배포하지 않음. 시스템에 설치된 글꼴을 통해 표시됨. 별도 번들하거나 이미지 글리프로 추출하는 경우는 현재 판정에 포함되지 않음 | **낮음 — 글꼴 미포함, 폴백 확인 권장** |
| 기본 Unicode 문자·XAML 도형 | 체크, 곱하기, 원, 화살표, 별 문자 및 Rectangle/Ellipse/Path 계열 UI 도형 | 특정 이미지 파일이나 외부 icon pack을 참조하지 않음. 일반 문자 또는 앱 XAML 구성요소 | 별도 외부 시각 파일 재배포 정황 없음. 시스템 글꼴 렌더링·프로젝트 텍스트 사용 | **낮음** |

위의 위험 등급은 침해 가능성의 확률이 아니라 현재 확보한 권리 증거와 배포 차단 필요성을 표시한다.

## 조사 방법과 범위

1. 저장소에서 SVG, PNG, ICO, OTF, TTF, JPEG, WebP, BMP, GIF, WOFF 계열 등 시각 파일을 열거했다. 기준일 현재 작업 디렉터리에는 해당 확장자 파일 **334개**가 존재하며, 이 중 다수는 `artifacts/` 아래 QA 기록용 자산 사본이다. 파일의 존재만으로 런타임 사용을 단정하지 않았다.
2. XAML, C#, 프로젝트 파일, MSIX 매니페스트에서 `FontIcon`, 글리프 코드, 글꼴 패밀리, 이미지·SVG 경로 및 아이콘 설정을 확인했다. 프로젝트의 직접 PackageReference에서는 별도 아이콘/폰트 세트 의존성을 찾지 못했다.
3. 저장소 내 `LICENSE`, `NOTICE`, `COPYING`, `OFL`, 저작자 표시 및 출처 문서를 찾았다. 앱 시각 자산에 적용되는 루트 라이선스·제3자 고지 목록은 찾지 못했다.
4. 글꼴 OTF의 이름·저작권·라이선스 메타데이터, PNG 제작 소프트웨어 메타데이터와 관련 Git 커밋 메시지를 확인했다. 커밋 작성자와 제작 도구 메타데이터는 권리 증명으로 취급하지 않았다.
5. 폰트 공식 upstream 라이선스와 Microsoft Learn의 FontIcon·시스템 글꼴 문서를 대조했다. 검색으로 추정되는 SVG 원본을 확정하지 않았다.

**한계:** upstream OTF와 저장소 OTF의 전체 바이너리 비교, 디자인 원본 파일 확인, 커밋 작성자의 권리 확인서, 제3자 소유권 데이터베이스 검색, 변호사 의견은 확보되지 않았다. 따라서 “미확인”은 “무허가”와 동의어가 아니며, 반대로 공개 저장소에 있다는 사실도 배포 허가를 뜻하지 않는다.

## 세부 조사 결과

### 1. Pretendard 및 Wanted Sans

배포 대상으로 잡힌 OTF는 아래 다섯 파일이다.

- `TimetableScheduler/Assets/Fonts/Pretendard-Bold.otf`
- `TimetableScheduler/Assets/Fonts/Pretendard-ExtraLight.otf`
- `TimetableScheduler/Assets/Fonts/Pretendard-Light.otf`
- `TimetableScheduler/Assets/Fonts/Pretendard-Regular.otf`
- `TimetableScheduler/Assets/Fonts/WantedSans-SemiBold.otf`

`TimetableScheduler/TimetableScheduler.csproj`의 Content 항목은 다섯 폰트와 `Assets/Fonts/README.txt`를 출력 폴더로 복사하도록 지정한다. `Styles/Typography.xaml`은 Pretendard의 네 굵기를 앱 본문에, Wanted Sans SemiBold를 제목 스타일에 연결한다. 따라서 폰트는 단순히 개발 PC에서만 사용되는 것이 아니라 통상 앱 출력물에 포함된다.

공식 [Pretendard LICENSE](https://github.com/orioncactus/pretendard/blob/main/LICENSE)와 [Wanted Sans OFL.txt](https://github.com/wanteddev/wanted-sans/blob/main/OFL.txt)는 두 폰트를 OFL 1.1로 표시한다. 라이선스는 폰트 단독 판매를 금지하지만 상용 소프트웨어와 함께 번들·배포·판매하는 것은 허용하고, 각 배포본에 저작권 고지와 라이선스를 포함하도록 요구한다. 수정본은 OFL로 배포해야 하며 예약 글꼴 이름 조건이 적용될 수 있다. 폰트 자체의 크레딧을 앱 화면에 별도로 표시하라는 조항은 확인되지 않았다. [OFL 1.1 원문](https://scripts.sil.org/OFL)은 이 조건을 설명한다.

저장소 증거와 차이는 다음과 같다.

- `Assets/Fonts/README.txt`는 “Pretendard-Regular만 포함”이라고 적었지만 프로젝트 파일은 Pretendard 4종과 Wanted Sans SemiBold까지 복사한다. 현재 README는 실제 포함 목록과 맞지 않는다.
- README는 전체 upstream `OFL.txt`가 동봉되어야 하며 아직 포함되지 않았다고 명시한다. 저장소 파일 검색에서도 별도의 `OFL.txt`/`LICENSE`를 찾지 못했다.
- OTF 메타데이터에는 Pretendard의 `Kil Hyung-jin`, Wanted Sans의 `Wanted Lab, Inc.` 저작권 표기와 OFL 1.1을 가리키는 짧은 라이선스 문자열/URL이 들어 있다. 라이선스 전문 자체가 OTF에 들어 있지는 않다. OFL은 쉽게 확인 가능한 바이너리 메타데이터 방식도 허용하므로, 짧은 문자열과 외부 URL이 해당 조건을 완전히 충족하는지 이 감사만으로 법적 확정할 수 없다. 프로젝트 README가 전문이 미포함이라고 직접 경고하는 상태이므로 배포 전 보완이 필요하다.
- 로컬 OTF의 upstream 릴리스·커밋과 SHA-256을 대조하지 않았다. 따라서 이름과 내부 메타데이터가 공식 배포판과 일치해도 해당 바이너리가 미수정 원본이라는 증거는 아직 부족하다.
- Pretendard 공식 LICENSE에는 Pretendard, Source, Inter, M PLUS 1 예약 이름이 기록되어 있다. 현재 앱이 표시하는 글꼴 이름이 수정본 이름인지 아닌지 조사되지 않았다. 수정본이면 원 이름을 그대로 쓰면 안 될 수 있다.

**판정:** 라이선스 종류 자체는 상용 앱 배포에 우호적이다. 이 저장소의 현재 번들 구성에 대한 조건 준수 증거가 불완전하므로 **배포 전 고지 동봉과 출처/해시 기록이 필요**하다. 이를 곧바로 라이선스 위반이라고 단정하지 않는다.

### 2. WinUI FontIcon 및 시스템 글꼴 아이콘

명시한 `FontFamily` 없이 사용하는 `FontIcon`은 Microsoft 문서상 `SymbolThemeFontFamily`를 사용한다. 문서는 Windows 11에서 기본 계열을 Segoe Fluent Icons로 설명하고, Windows 10 버전 20H2 이하에서는 Segoe MDL2 Assets로 대체한다고 설명한다. 이 프로젝트는 `TargetPlatformMinVersion=10.0.17763.0`을 선언하므로 20H2보다 이전의 Windows 10도 대상 범위에 들어간다. 같은 Private Use Area 코드가 서로 다른 시스템 폰트에서 표시될 수 있어 자산별 디자인 일관성은 배포 대상 OS에서 별도로 확인할 필요가 있다. 이 호환성 차이는 저작권 위반 자체를 뜻하지 않는다. [Microsoft FontIcon 문서](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.fonticon?view=windows-app-sdk-2.0), [Segoe Fluent Icons 안내](https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-fluent-icons-font)

#### XAML 글리프 코드와 위치

아래 표에서 `Controls/`와 `Views/`로 시작하는 경로는 `TimetableScheduler/` 기준 상대 경로다.

| 소스 | 직접 선언한 코드포인트 |
|---|---|
| `Controls/AppSidebar.xaml` | `E71D`, `E787`, `E81C`, `E8A5`, `E77B`, `E80F`, `E71C`, `E82D`, `E895`, `E713`, `E897` |
| `Controls/AppTitleBar.xaml` | `E72B`, `E700`, `E81C`, `E897` |
| `Views/Pages/AutoScheduleSettingsPage.xaml` | `E73E` |
| `Views/Pages/BackupRestorePage.xaml` | `E896`(2회), `E73E`, `E72C`, `E753` |
| `Views/Pages/CourseManagementPage.xaml` | EmptyState `E8A5` |
| `Views/Pages/ChangeHistoryPage.xaml` | EmptyState `E81C` |
| `Views/Pages/ExportPage.xaml` | `E73E`, `E896` |
| `Views/Pages/ExcelImportPage.xaml` | `E898`, `E73E` |
| `Views/Pages/ManualEditPage.xaml` | `E7A7`, `E7A6`, `E738`, `E710`, `E9A6`, `E73E`, `E712`, `E711` |
| `Views/Pages/HelpPage.xaml` | `E715` |
| `Views/Pages/NewProjectMethodPage.xaml` | `E710`, `E8C8`, `E8E5` |
| `Views/Pages/ProjectListPage.xaml` | `E73E`; EmptyState `E721`, `E8A5` |
| `Views/Pages/ProfessorManagementPage.xaml` | EmptyState `E77B` |
| `Views/Pages/ValidationReportPage.xaml`, `Views/Pages/ReadinessIssuesPage.xaml` | EmptyState `E7BA` |
| `Views/Pages/RoomManagementPage.xaml` | EmptyState `E80F` |
| `Views/Pages/TimetableViewerPage.xaml` | `E70F`, `E738`, `E710`, `E9A6`, `E896` |
| `Views/Pages/SchedulingRulesPage.xaml` | EmptyState `E71C` |
| `Views/Pages/SavedTimetablePage.xaml` | `E76B`, `E8C8`, `E74D` |
| `Views/Pages/SemesterSettingsPage.xaml` | `E7C3`, `E73E` |
| `Controls/EmptyState.xaml` | 호출부에서 전달한 Glyph 값을 FontIcon에 연결 |

코드에서 만드는 아이콘도 있다. `ManualEditPage.xaml.cs`에는 `E814` 또는 `E73E`, `ProjectReadinessPage.xaml.cs`에는 `U+E73E` 및 `U+E91F`, `SavedTimetablePage.xaml.cs`에는 `E76B` 및 `E76C`가 나온다. 테스트 파일의 FontIcon 문자열 검사는 UI 자산 사용처로 분류하지 않았다.

Segoe Fluent Icons는 Windows 11에 기본 제공되며, Microsoft는 디자인 리소스의 독립 폰트를 개발에 사용할 수 있지만 다른 플랫폼에 함께 배포할 수 없다고 안내한다. Microsoft 글꼴 FAQ는 Windows에 포함된 글꼴의 화면 렌더링을 허용하는 반면, 글꼴 파일 복사·다른 컴퓨터로 재배포·형식 변환은 일반적으로 허용하지 않는다고 적고 있다. 따라서 현재처럼 글꼴 파일을 프로젝트에 넣지 않고 시스템 `FontIcon`으로 표시하는 상태와, glyph 윤곽을 SVG로 빼거나 Windows 글꼴을 파일로 함께 넣는 상태는 구별해야 한다. [Microsoft Segoe Fluent Icons 안내](https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-fluent-icons-font), [Windows 글꼴 재배포 FAQ](https://learn.microsoft.com/en-us/typography/fonts/font-faq)

### 3. SVG 아이콘

#### `calendar.svg`

파일은 SVG `rect`/`path`/`circle` 같은 원시 벡터 요소로 작성되어 있고, `AppSidebar.xaml`에서만 실제 이미지로 표시된다. 현재 파일의 코드에는 외부 참조, 출처 URL, 라이선스 표기가 없다. 이 대화에서 사용자의 변경 요청에 따라 기존 FontIcon 글리프 윤곽을 추출하지 않고 새 SVG 도형을 작성했다는 작업 기록은 있다. 그 사실만으로 AI 산출물의 권리 귀속·보증이나 배포 허가가 저장소에서 정식으로 문서화된 것은 아니다. 따라서 형식적 권리 기록은 미완료로 둔다.

#### `check.svg`, `copy.svg`, `trash.svg`

세 파일은 간단한 path와 `currentColor`로 구성된다. `check.svg`와 `trash.svg`는 프로젝트 파일의 출력 복사 대상으로 명시되어 있고, `copy.svg`는 프로젝트 Content 목록에 들어 있지 않다. 세 파일 모두 코드에서 직접 경로를 불러오는 참조는 찾지 못했다. Git 이력에는 변경 작성자/시점이 있으나 어느 upstream 아이콘 세트에서 왔는지, 직접 그렸는지, 상용 재사용 권한을 받았는지를 뒷받침하는 문서가 없다. 검색 결과가 특정 원본을 반환하지 않았다는 사실은 오리지널이라는 증거가 아니다.

#### SVG 이력

- `check.svg`: Git 커밋 `cc3fa55` (2026-09-23, “디자인 수정 완료”)
- `copy.svg`, `trash.svg`: Git 커밋 `fafc5dd` (2026-09-23, “기타 수정”)
- 위 커밋 작성자 표시는 변경 제출자를 식별하는 증거이며 최초 제작자, 라이선스 부여자 또는 저작권 소유자를 증명하지 않는다.

### 4. 로고, 실행 파일 아이콘 및 앱 이미지

#### WinUI 앱 자산

Git HEAD에 포함된 앱 자산은 다음과 같다. 아래 PNG 8개는 감사 기준일 현재 작업 디렉터리에서 삭제 상태다(다음 절 참조). `app.png`는 Git HEAD에만 있고 현재 작업 디렉터리에서는 삭제 상태이며, 프로젝트 파일과 MSIX 매니페스트의 직접 참조 목록에서도 찾지 못했다. `app-dark.ico`는 현재 작업 디렉터리에만 있는 untracked 파일로 별도 조사했다.

- `TimetableScheduler/Assets/app.ico`, `TimetableScheduler/Assets/app.png`
- `TimetableScheduler/Assets/LockScreenLogo.scale-200.png`
- `TimetableScheduler/Assets/SplashScreen.scale-200.png`
- `TimetableScheduler/Assets/Square150x150Logo.scale-200.png`
- `TimetableScheduler/Assets/Square44x44Logo.scale-200.png`
- `TimetableScheduler/Assets/Square44x44Logo.targetsize-24_altform-unplated.png`
- `TimetableScheduler/Assets/StoreLogo.png`
- `TimetableScheduler/Assets/Wide310x150Logo.scale-200.png`
- `TimetableScheduler/Assets/app-dark.ico` (현재 작업 디렉터리의 untracked 파일)

`TimetableScheduler.csproj`는 `app.ico`를 ApplicationIcon으로 선언하고 `app.ico`와 `app-dark.ico`를 출력 폴더에 복사한다. `MainWindow.xaml.cs`는 Windows 테마에 따라 두 ICO 중 하나를 창 아이콘으로 선택한다. 프로젝트 파일은 패키지 PNG 7개를 Content 항목으로 지정하고, `Package.appxmanifest`는 StoreLogo와 타일/시작 화면 이미지를 가리킨다. 이전 작업 디렉터리 파일을 시각적으로 확인했을 때 주요 PNG와 ICO에는 졸업모 형태의 그림이 있었다. 형태가 비슷하다는 이유로 이미지 간 원본·저작권 소유가 같다고 판단하지 않았다.

Git 이력의 주된 앱 아트 커밋 `0a4b4bf`(2026-08-29, 메시지 “마이너 수정”)와 이미지 PNG 메타데이터의 `Software=Celsys Studio Tool`은 제작 도구·수정 기록을 나타낼 뿐, 실제 제작자나 제3자 라이선스를 입증하지 않는다. `app-dark.ico`는 Git 이력이 없는 현재 untracked 자산이라 해당 변경 기록도 없다. 원본 그래픽, 구입 기록, 디자이너 확인, 공개 라이선스가 발견되지 않았다. 따라서 로고를 상업 제품에 포함하거나 변경·재배포할 권한은 미확인이다.

#### WPF 아이콘

`wpf/TimetableScheduler.Wpf/Assets/app.ico`는 WPF 프로젝트의 ApplicationIcon과 `MainWindow.xaml` 창 아이콘으로 사용된다. `fcddf2f`(2026-07-29) 이력으로 존재 시점만 확인된다. WinUI의 `Assets/app.ico`와 별도 경로·파일이며, 시각적 유사성이나 저장소 작성자만으로 소유권을 추정하지 않았다. 상업 배포 권리와 원본은 미확인이다.

#### 문서 이미지

`docs/implementation/archive/07-wpf-unified-timetable-reference.png`는 문서/구현 이력에 포함된 UI 스크린샷이다. 커밋 `d94b490`(2026-07-23, “시간표 꾸미기”)은 파일이 저장소에 추가된 시점을 보여주지만 촬영자나 화면 내 외부 콘텐츠의 권리 확인은 아니다. 런타임 앱에 포함되지는 않으나 소스 저장소를 배포할 때 함께 복사될 수 있다.

### 5. Cascadia Mono, Consolas, Unicode 문자 및 XAML 도형

`Styles/Typography.xaml` 95행의 `Cascadia Mono`, WPF `ManualEditView.xaml` 433·452행의 `Consolas`는 이름만 참조하며 글꼴 바이너리는 저장소에 없다. Microsoft의 Cascadia upstream 저장소는 OFL 1.1 라이선스와 예약 이름 `Cascadia Code`를 공개한다. 다만 현재 설치된 폰트 파일의 출처나 버전을 앱 저장소가 고정하지 않는다. 글꼴을 앱에 별도로 포함한다면 해당 파일 버전의 라이선스와 고지를 함께 검증해야 한다. [Microsoft Cascadia LICENSE](https://github.com/microsoft/cascadia-code/blob/main/LICENSE)

일반 텍스트로 `✓`, `×`, `●`, `→`, `★`를 표시하는 코드가 있다. 확인 위치는 `TimetableScheduler/Views/Pages/ProjectListPage.xaml.cs`, `TimetableScheduler/Services/SchedulerDisplayModels.cs`, `TimetableScheduler/Controls/TimeSlotPickerControl.xaml.cs`, `TimetableScheduler/Views/Pages/ManualEditPage.xaml.cs`, `TimetableScheduler/Dialogs/CommonDialogs.xaml`, `TimetableScheduler/Views/Pages/ReadinessIssuesPage.xaml`, `wpf/TimetableScheduler.Wpf/Views/DataInputView.xaml`, `wpf/TimetableScheduler.Wpf/Views/ResultsView.xaml`, `wpf/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`, `wpf/TimetableScheduler.ViewModel/Grid/CellAssignment.cs`, `Shared/TimetableScheduler.ViewModel/Pages/DataInputViewModel.cs`, `Shared/TimetableScheduler.ViewModel/Grid/CellAssignment.cs` 등이다. 이들은 별도 SVG/아이콘 파일이 아니라 일반 Unicode 문자다.

XAML에서 `Rectangle`, `Ellipse`, `Path` 등의 도형을 만들어 표시하는 사례도 조사했으며, 외부 파일 경로로 읽는 추가 이미지·SVG 자산은 발견하지 못했다.

### 6. QA 산출물 자산 사본

`artifacts/`에는 아래 **19개 `Assets` 하위 폴더**가 있으며 앱 글꼴, 아이콘, 로고 이미지를 반복 저장한다. 이 사본은 새로운 라이선스 출처를 만들지 않고 동일한 권리 미확인 자산을 저장소에 추가로 포함한다. 이전 SHA-256 대조에서 대부분은 주 앱 자산과 바이트 동일했고, `artifacts/ui-qa`에 과거 `trash.svg` 변형본이 있었다. 현재 본 저장소의 PNG 삭제·ICO 변경 상태 때문에 현재 작업본 전체가 동일하다고 보장하지 않는다.

- `artifacts/onboarding-center-defocus-qa/Assets/`
- `artifacts/onboarding-centered-input-qa/Assets/`
- `artifacts/onboarding-dialog-icon-qa/Assets/`
- `artifacts/onboarding-formcard-removal-qa/Assets/`
- `artifacts/onboarding-layout-qa-recheck/Assets/`
- `artifacts/onboarding-layout-qa/Assets/`
- `artifacts/onboarding-reset-qa/Assets/`
- `artifacts/optional-school-onboarding-qa/Assets/`
- `artifacts/preview-database-location-qa/Assets/`
- `artifacts/responsive-onboarding-qa/Assets/`
- `artifacts/ui-qa-192-final/Assets/`
- `artifacts/ui-qa-192/Assets/`
- `artifacts/ui-qa-193/Assets/`
- `artifacts/ui-qa-194/Assets/`
- `artifacts/ui-qa-195/Assets/`
- `artifacts/ui-qa-196/Assets/`
- `artifacts/ui-qa-197/Assets/`
- `artifacts/ui-qa-step-circle/Assets/`
- `artifacts/ui-qa/Assets/`

## 작업 디렉터리와 배포 증거의 불일치

감사 중 현재 작업 디렉터리에서 아래 여덟 PNG가 삭제 상태이고 `TimetableScheduler/Assets/app.ico`가 수정 상태임을 Git이 표시했다.

- 삭제 상태: `LockScreenLogo.scale-200.png`, `SplashScreen.scale-200.png`, `Square150x150Logo.scale-200.png`, `Square44x44Logo.scale-200.png`, `Square44x44Logo.targetsize-24_altform-unplated.png`, `StoreLogo.png`, `Wide310x150Logo.scale-200.png`, `app.png`
- 수정 상태: `TimetableScheduler/Assets/app.ico`
- 추가 상태: `TimetableScheduler/Assets/app-dark.ico` (untracked; `MainWindow.xaml.cs`에서 선택되고 `.csproj`에서 출력 복사)

이 상태는 본 감사에서 변경하지 않았다. `.csproj`와 `Package.appxmanifest`는 삭제된 일부 파일을 계속 참조한다. **현재 체크아웃에서 실제 설치 패키지 생성이 가능한지 확인하지 않았으며**, 배포 직전 PNG 존재 여부, 아이콘 파일 형식과 매니페스트 참조 일치 여부를 별도 검증해야 한다. 권리 조사 결과와 파일 누락/패키지 기능 검증 결과를 혼동하지 않는다.

## 저장소에 있는 증거와 없는 증거

### 확인한 증거

- Pretendard upstream 라이선스와 Wanted Sans upstream OFL 전문, Microsoft Learn의 시스템 FontIcon/글꼴 안내
- 앱 프로젝트 파일과 패키지 매니페스트의 자산·폰트 포함 및 참조 항목
- XAML/C#의 glyph, 글꼴 패밀리, SVG 참조
- OTF 내부 저작권·라이선스 짧은 메타데이터와 PNG의 제작 소프트웨어 메타데이터
- 관련 SVG, 앱 이미지, WPF ICO 및 문서 스크린샷의 Git 변경 이력
- 글꼴 README의 구체적인 배포 라이선스 누락 문구

### 찾지 못한 증거

- 프로젝트 전체 라이선스나 시각 자산 전용 LICENSE/NOTICE/THIRD-PARTY-NOTICES
- 앱 로고, WPF 아이콘, `check.svg`, `copy.svg`, `trash.svg`, 문서 스크린샷의 원본 URL, 원 저작자, 구매 영수증, 권리 양도서, 사용 허가서 또는 재배포 가능한 라이선스
- 다섯 OTF 각각의 다운로드 URL, upstream 릴리스/커밋 고정 정보, 저장소 커밋 당시 SHA-256 대조 기록
- 폰트와 이미지의 패키지 최종 결과물에 실제 어떤 라이선스 파일이 들어가는지 확인한 배포 산출물
- 삭제 PNG가 의도된 변경인지, 수정된 앱 ICO와 추가된 다크 테마 ICO의 출처·권리 상태가 무엇인지 설명하는 감사 기록

## 배포 전 조치 목록

1. Pretendard와 Wanted Sans의 공식 LICENSE/OFL 전문을 각 배포 패키지에서 사용자가 확인 가능한 위치에 포함한다. OTF의 내부 짧은 metadata/URL이 조건에 충분하다고 가정하지 말고, 지금처럼 로컬 안내도 전문 미포함을 경고하는 경우 텍스트 라이선스를 함께 싣는다.
2. `Assets/Fonts/README.txt`의 실제 폰트 목록을 다섯 OTF와 맞추고 Wanted Sans의 출처, 버전/릴리스, 원본 URL, 각 파일 SHA-256, 저작권 표기를 기록한다. 공식 upstream 파일과 해시를 비교해 원본 여부와 수정 여부를 확인한다.
3. 앱 로고/PNG/ICO, WPF ICO, SVG 세 파일, 문서 스크린샷은 제작자의 확인 가능한 권리 증빙이나 사용 허가를 확보한다. 증빙을 확보할 수 없는 파일은 프로젝트가 소유한 새 디자인으로 교체하거나 배포 대상에서 제외한다. 단순히 사내 Git 작성자가 추가했다는 이유만으로 권리가 입증되는 것은 아니다.
4. `calendar.svg`의 제작자·권리 상태와 앱 배포에 적용되는 프로젝트 라이선스를 저장소 문서에 명시한다.
5. Windows `FontIcon`은 현재 방식처럼 OS 기본 글꼴을 참조하고 Microsoft 글꼴 파일을 추출·복사·SVG화하지 않는다. 최소 지원 Windows에서 PUA 글리프 렌더링이 의도대로 보이는지 별도 호환성 검증을 한다.
6. 배포 대상 시점의 PNG와 ICO가 존재하고, 매니페스트/프로젝트 파일 경로와 실제 파일 형식이 맞는지 확인한다. 이 감사는 패키지 빌드·설치 시험을 실행하지 않았다.
7. `artifacts/*/Assets`에 남은 이전 사본에 권리 미확인 파일이 포함되어 있다. 저장소를 외부 공개/납품할 경우 각 사본도 배포물에 포함된다는 점을 고려해 정리 여부를 결정한다.

## 공식 외부 근거

- [Pretendard 공식 LICENSE](https://github.com/orioncactus/pretendard/blob/main/LICENSE)
- [Wanted Sans 공식 OFL.txt](https://github.com/wanteddev/wanted-sans/blob/main/OFL.txt)
- [SIL Open Font License 1.1](https://scripts.sil.org/OFL)
- [Microsoft Learn: Segoe Fluent Icons](https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-fluent-icons-font)
- [Microsoft Learn: FontIcon 기본 글꼴과 OS 버전 동작](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.fonticon?view=windows-app-sdk-2.0)
- [Microsoft Learn: Windows 글꼴 재배포 FAQ](https://learn.microsoft.com/en-us/typography/fonts/font-faq)
- [Microsoft Cascadia Code 공식 LICENSE](https://github.com/microsoft/cascadia-code/blob/main/LICENSE)

## 용어 정리

- **OFL 1.1:** 글꼴을 사용·수정·재배포할 수 있게 하는 SIL 라이선스다. 글꼴 단독 판매 금지, 라이선스·저작권 고지 동봉, 수정본의 이름·라이선스 조건이 있다.
- **PUA(Private Use Area):** Unicode에서 일반 문자 의미를 정하지 않은 영역이다. Windows 아이콘 글꼴이 여기에 기호를 배정하므로 글꼴이 다르면 같은 코드가 다른 모양이거나 빈 문자로 보일 수 있다.
- **SHA-256 해시:** 파일 내용을 바탕으로 계산한 식별값이다. upstream 파일과 저장소 파일의 해시를 비교하면 바이트가 동일한지 확인할 수 있지만, 파일의 저작권 소유자를 증명하지는 않는다.

