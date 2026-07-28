# University Timetable System

## 협업 빌드 기준

이 저장소는 WinUI 3 앱과 여러 `Shared` 프로젝트로 구성되어 있습니다.
컴파일 오류를 줄이려면 일부 폴더만 전달하지 말고 저장소 루트 전체를
Git으로 공유하세요.

## 필수 환경

- Windows 10 1809 이상
- Visual Studio 2022 17.14 이상
- .NET SDK 9.0.300 이상
- Visual Studio workload:
  - .NET desktop development
  - Windows application development

`global.json`이 .NET SDK 기준을 고정하므로, SDK가 맞지 않으면 먼저 SDK를
설치한 뒤 다시 빌드하세요.

## 빌드 방법

저장소 루트에서 실행합니다.

```powershell
dotnet restore TimetableScheduler\TimetableScheduler.sln
dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64
```

ARM64 Windows 장비에서는 아래처럼 빌드할 수 있습니다.

```powershell
dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=ARM64
```

## 전달 전 확인

코드를 넘기기 전에 아래를 확인하세요.

```powershell
git status --short
dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64
```

`git status --short`에 필요한 `.cs`, `.xaml`, `.csproj`, `.sln`, 문서 파일이
남아 있으면 커밋 또는 전달 대상에 포함해야 합니다. `bin`, `obj`, `.vs`,
`*.user` 파일은 개인 PC에서만 생기는 파일이라 공유하지 않습니다.

## 자주 나는 원인

- `Shared` 폴더를 빼고 `TimetableScheduler` 폴더만 전달함
- `.sln`, `.csproj`, `global.json` 변경을 빼고 소스 파일만 전달함
- 서로 다른 .NET SDK 또는 Visual Studio 버전으로 빌드함
- x64 PC에서 ARM64 설정으로 빌드하거나, 반대로 ARM64 PC에서 x64만 빌드함
- 커밋되지 않은 변경 파일이 남아 있는 상태로 일부 파일만 압축해서 전달함
