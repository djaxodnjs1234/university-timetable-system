# Development

## Environment

- Windows 11, **.NET 10 SDK for Windows x64**. `global.json` requires SDK `10.0.100` with `latestFeature` roll-forward, so use a `10.0.x` SDK at least that version. Release 1.2.2 was built and verified with SDK `10.0.404`; SDK 9 cannot build this project. Download **Build apps → SDK → Windows x64** from the [official .NET 10 page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
- If the default `dotnet` is older, point to the 10.x SDK:
  `DOTNET_ROOT=<sdk dir>`, `PATH=<sdk dir>;...`, `DOTNET_MULTILEVEL_LOOKUP=0`.
- This SDK requirement is for developers. The distributed installer includes the .NET 10 runtime (release 1.2.2: `Microsoft.NETCore.App` `10.0.15`) and Windows App SDK components. End users do not install .NET Runtime, Desktop Runtime, the SDK, or Visual Studio separately. The publish profile has `SelfContained=true`; the app project has `WindowsAppSDKSelfContained=true`.
- Local tools (`dotnet tool restore`): JetBrains ReSharper command line tools, pinned in `dotnet-tools.json`.

## Commands (repo root, PowerShell)

```powershell
dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64
dotnet test tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj -c Debug
.\scripts\run-startup-smoke-test.ps1      # builds to a temp folder, starts the app on a fresh temp data dir
```

Code inspection (writes a SARIF report outside the source tree):

```powershell
dotnet tool run jb -- inspectcode TimetableScheduler\TimetableScheduler.sln `
  "--properties:Platform=x64;Configuration=Debug" --no-updates `
  "--toolset-path=<sdk dir>\sdk\<version>\MSBuild.dll" "--dotnetcore=<sdk dir>\dotnet.exe" `
  "--output=artifacts\analysis\inspectcode.sarif"
```

## Running safely

Set `TIMETABLE_DATA_DIRECTORY` to an empty folder to run the app on an isolated database. Without it the app uses
`%LOCALAPPDATA%\TimetableScheduler\data` — the real user data. Never delete that folder or `bin\**\data`
folders when cleaning; they can hold working databases and backups.

## Tests

Each change to behavior needs a test in `tests/TimetableScheduler.Data.Tests`. UI behavior is checked by running
the app (UI Automation scripts are not committed). Do not weaken a validation to make a test pass.

## Files you must not edit by hand

- `docs/examples/2026-1학기_예시프로젝트.db` — regenerate with `ReleaseExample` (see `docs/example-sources.md`).
- `docs/database/current-sqlite-schema.dbml` — update together with `SqliteSchema.cs` migrations.
