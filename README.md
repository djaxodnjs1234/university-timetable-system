<div align="center">
  <img src="TimetableScheduler/Assets/Square150x150Logo.scale-200.png" width="80" alt="TIMETABLE AI 아이콘" />
  <h1>TIMETABLE AI</h1>
  <p>수업 조건 입력부터 자동 편성, 직접 수정, 최종 검증까지.<br />대학 시간표 업무를 한곳에서 처리하는 Windows 프로그램입니다.</p>
  <p><strong>Windows 10 · 11 / Intel·AMD 64비트 / 한국어 / v1.2.5</strong></p>
  <p>
    <a href="https://github.com/djaxodnjs1234/university-timetable-system/releases/latest"><strong>설치 파일 받기</strong></a>
    &nbsp;·&nbsp;
    <a href="#처음-사용하기">처음 사용하기</a>
    &nbsp;·&nbsp;
    <a href="docs/user-guide.md">상세 사용법</a>
    &nbsp;·&nbsp;
    <a href="docs/releases/1.2.5.md">업데이트 내용</a>
  </p>
</div>

![실제 앱의 시간표 조회 화면 — 연습용 예시 데이터](docs/manual/shots/11-viewer.png)

> 실제 프로그램에서 연습용 예시를 열어 촬영한 화면입니다. 예시의 교수·과목 이름은 공개 자료를 참고했으며, 강의실과 배정 결과는 연습용입니다.

## 할 수 있는 일

| 수업 조건 정리 | 시간표 만들기 | 검토하고 공유하기 |
|---|---|---|
| 학기별 프로젝트 관리 | 조건에 맞는 자동 편성 후보 생성 | 오류·미배치 수업 확인과 최종 확정 |
| 교과목·교수·강의실·편성 규칙 입력 | 저장한 시간표 직접 수정 | 통합·학년별·교수별·강의실별 조회 |
| 개설강좌 Excel 가져오기 | 미완성 작업 임시 저장과 이어서 편집 | Excel 내보내기와 프로젝트 파일 전달 |

## 설치하기

1. **[최신 배포 페이지](https://github.com/djaxodnjs1234/university-timetable-system/releases/latest)**에서 **`TIMETABLE-AI-1.2.5-Setup-x64.exe`**를 받습니다. GitHub 로그인은 필요 없습니다.
2. 설치 파일을 실행하고 한국어 안내를 따릅니다. 앱은 현재 Windows 계정에 설치됩니다.
3. 설치가 끝나면 **TIMETABLE AI**를 실행합니다.

**사용자는 .NET이나 Visual Studio를 따로 설치하지 않아도 됩니다.** 필요한 실행 구성요소를 설치 파일에 포함했습니다. Microsoft Visual C++ 구성요소 설치에는 관리자 허용이 필요할 수 있으며, 재시작 안내가 나오면 PC를 재시작하세요.

- 대상: Windows 10 1809 이상 또는 Windows 11, Intel·AMD 64비트 PC.
- Windows 11에서 설치·실행을 확인했습니다. Windows 10 22H2의 실제 사용자 PC에서도 아래 nxWeb 충돌을 조치한 뒤 실행을 확인했습니다.
- 설치 파일은 개발자 코드 서명이 없어 Windows 경고가 표시될 수 있습니다. 배포 페이지의 확인값(`.sha256`)으로 파일을 확인할 수 있습니다.
- `Source code`는 개발용 소스이고 `.sha256`은 확인값입니다. 설치할 때는 **Setup-x64.exe**를 선택하세요.

## 처음 사용하기

**처음에는 ‘연습용 예시’로 화면을 익혀 보세요.** 최초 실행 시 자동으로 추가되며, 학교·담당자 입력은 나중에 해도 됩니다. 이어지는 사용법 안내는 건너뛰거나 도움말에서 다시 볼 수 있습니다.

![전체 프로젝트에서 연습용 예시를 여는 실제 화면](docs/manual/shots/03-projects.png)

| 순서 | 화면에서 할 일 |
|---|---|
| **1. 프로젝트 열기** | **전체 프로젝트 → 연습용 예시 → 프로젝트 열기**. 실제 업무는 **＋ 새 프로젝트**로 별도로 시작합니다. Excel 자료가 있으면 **Excel에서 시작**을 선택합니다. |
| **2. 조건 입력하기** | **교과목 관리·교수 관리·강의실 관리**에서 수업 시간, 수강 인원, 불가 시간과 정원을 입력하고 **편성 규칙 관리**에서 필요한 조건을 정합니다. |
| **3. 시간표 만들기** | **시간표 준비**에서 미완료 항목을 확인한 뒤 **자동 편성 설정**에서 후보 수와 제한 시간을 정하고 **자동 편성 시작**을 누릅니다. 원하는 후보를 저장합니다. |
| **4. 수정·검증·공유하기** | 저장 시간표의 **수정하기**에서 배치를 조정합니다. 오류나 미배치 수업이 남아도 임시 저장할 수 있습니다. **최종 검증**에서 오류를 해결해 확정하고 **Excel 내보내기**로 공유합니다. 오류가 남아 있어도 경고를 확인하고 내보낼 수 있습니다. |

![후보 수와 계산 시간을 정하는 실제 자동 편성 설정 화면](docs/manual/shots/10-generate-settings.png)

[그림으로 보는 사용설명서 PDF](output/pdf/TIMETABLE_AI_사용설명서.pdf)와 [상세 사용 안내](docs/user-guide.md)에서 화면별 설명과 Excel 입력 방법을 확인하세요. 설치 폴더에도 **사용설명서.pdf**가 있습니다.

## 다른 PC로 작업 옮기기

보내는 PC에서 **전체 프로젝트 → 선택한 프로젝트 백업**으로 `.db` 파일을 저장합니다. 받는 PC에서는 **프로젝트 불러오기 → 새 프로젝트로 추가**로 엽니다. 기존 프로젝트를 유지하면서 별도 프로젝트로 추가합니다.

파일을 주고받은 뒤 각 PC의 수정 내용은 자동으로 합쳐지지 않습니다. 최종본을 관리할 담당자를 정해 주세요.

## 문제가 생기면 진단 기록 보내기

앱이 실행·화면 이동·오류 기록을 **최근 14일 동안 용량 제한과 함께 자동 보관**합니다. 개발자에게 보낼 파일은 직접 저장합니다.

- **앱이 열릴 때:** **앱 설정 → 진단 기록 저장**에서 ZIP 파일을 저장하세요.
- **창이 뜨지 않을 때:** 시작 메뉴에서 **TIMETABLE AI 진단 기록 저장**을 실행하세요. 바탕화면에 ZIP 파일이 만들어집니다. 설치 폴더의 **진단기록저장.cmd**도 같습니다.
- 저장한 ZIP과 **문제가 발생한 작업 순서**를 설치 파일을 전달한 담당 개발자에게 보내 주세요.



진단 파일에는 앱·Windows 버전, 실행·오류 기록과 읽을 수 있는 Windows 충돌 기록이 들어갑니다. **프로젝트 DB·백업·Excel 파일은 포함하지 않으며 자동 전송하지 않습니다.** 오류 문구나 파일 경로가 포함될 수 있으므로 담당 개발자에게 직접 전달하세요. [GitHub Issues](https://github.com/djaxodnjs1234/university-timetable-system/issues)에는 증상과 발생 순서를 남길 수 있습니다.

### 확인된 실행 충돌: TouchEn nxWeb

일부 PC의 **TouchEn nxWeb 1.0.1.10**에서 앱이 시작 전에 종료되는 충돌을 확인했습니다. 사용자는 해당 보안 프로그램 제거·재시작 후 정상 실행을 확인했습니다. nxWeb이 필요한 PC는 제공 기관의 공식 개선 버전으로 업데이트하세요. 학교 관리 PC는 관리자에게 업데이트를 요청하세요. [확인 기록과 조치 방법](docs/reports/windows-10-nxweb-startup-diagnosis.md)

## 업데이트와 데이터 보관

중요한 프로젝트를 백업하고 앱을 닫은 뒤 새 Setup을 실행하면 됩니다. **설치·업데이트·제거 시 작업 데이터는 삭제하지 않습니다.** 실제 데이터는 `%LOCALAPPDATA%\TimetableScheduler\data`에 보관됩니다.

## 문서

[사용 안내](docs/user-guide.md) · [제약조건](docs/constraints.md) · [제약조건 PDF](output/pdf/TIMETABLE_AI_제약조건_안내.pdf) · [예시 자료 출처](docs/example-sources.md) · [변경 내용](docs/releases/1.2.5.md)

<details>
<summary><strong>개발자 안내</strong></summary>

.NET 10 SDK **Windows x64**가 필요합니다. `global.json`에 따라 `10.0.100` 이상의 `10.0.x` SDK를 사용합니다. 1.2.5 배포 빌드는 SDK `10.0.405`를 사용하며, 사용자용 설치 파일에는 .NET Runtime `10.0.16`을 포함합니다.

```powershell
dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64
dotnet test tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj -c Release
.\scripts\publish-release.ps1
```

사용자 자료와 분리해 실행하려면 `TIMETABLE_DATA_DIRECTORY`를 별도의 시험 폴더로 지정하세요. 이때 진단 기록도 해당 폴더 아래 `logs`에 보관됩니다.

[구조](docs/architecture.md) · [개발·테스트](docs/development.md) · [데이터](docs/data.md) · [배포](docs/release.md)

</details>

## 라이선스

앱은 [MIT License](LICENSE)로 배포합니다. 포함된 Pretendard·Wanted Sans 글꼴에는 각 글꼴의 별도 이용허락 조건이 적용됩니다.
