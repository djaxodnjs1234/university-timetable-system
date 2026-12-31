# Release

## Build the installer

```powershell
.\scripts\publish-release.ps1
```

Steps: build the manual (`scripts/build-manual.ps1`: `docs/manual/manual.html` + `shots/` → PDF with Edge) → Release tests → `ReleaseExample --create` + `--verify` → `dotnet publish` (win-x64, self-contained) →
copy guides, the current constraints PDF, startup-check.cmd and third-party licenses → verify the Microsoft signature of `VC_redist.x64.exe` (cached in
`artifacts\releases\prerequisites`) → ISCC compiles `installer\TimetableScheduler.iss` → SHA-256.
Output (gitignored): `artifacts\releases\TIMETABLE-AI-<version>-Setup-x64.exe` and `.sha256`.
Keep the output path short: deep paths break the license copy step (Windows path limit).
Version comes from `<Version>` in `TimetableScheduler/TimetableScheduler.csproj`.

The pipeline also publishes `scripts/Diagnostics/Diagnostics.csproj` self-contained
and copies its four `TimetableDiagnostics.*` launch files beside the app. Both
executables use the same bundled .NET runtime. Do not ship a framework-dependent
diagnostic executable that requires users to install .NET separately.

## Inno Setup

Inno Setup 6.7.3, official release `https://github.com/jrsoftware/issrc/releases/download/is-6_7_3/innosetup-6.7.3.exe`
(SHA-256 `9c73c3bae7ed48d44112a0f48e66742c00090bdb5bef71d9d3c056c66e97b732`, signed by Pyrsys B.V.). License: the
Inno Setup license (free, redistribution of produced installers allowed). `ISCC.exe` is searched in `$env:ISCC_PATH`,
`%LOCALAPPDATA%\Programs\Inno Setup 6`, then Program Files. Silent per-user install:
`innosetup-6.7.3.exe /VERYSILENT /CURRENTUSER`.

## Installer behavior

Per-user (no admin), Korean wizard, fixed `AppId` (never change it: updates replace the same app), Start Menu
shortcut, optional desktop shortcut, VC++ x64 runtime installed if missing or older than the bundled Microsoft installer version. This machine-wide prerequisite may require administrator approval. The Start Menu startup-check shortcut records local host startup diagnostics and calls `실행오류수집.cmd` to collect the last seven days of Windows Application Error / Windows Error Reporting events for `TimetableScheduler.exe` only (at most 20). The standalone collector also works without reinstalling the app. It writes `startup-crash.txt` beside the existing logs; neither script reads databases or uploads files.
No `[UninstallDelete]`: databases/backups in `%LOCALAPPDATA%\TimetableScheduler` survive update and uninstall.
**The installer is not code-signed.** Do not describe it as signed unless a certificate is added to the pipeline.

Starting in 1.2.5, normal app startup/navigation/errors/shutdown are recorded in
`app-yyyyMMdd.log`. Retention is 14 calendar days, with one 1MB current and one 1MB
previous log per day. Only named diagnostic logs are pruned. With an isolated
`TIMETABLE_DATA_DIRECTORY`, logs are written in its `logs` subdirectory.

Settings **진단 기록 저장** saves a ZIP chosen by the user. The Start Menu shortcut
**TIMETABLE AI 진단 기록 저장** / `진단기록저장.cmd` runs the independent console tool
and saves a ZIP on the desktop even if WinUI cannot initialize. ZIPs contain app/OS
versions, whitelisted log files and up to 20 matching Windows crash events from the
last 7 days. Each source log contributes at most its last 1MB, with at most 32MB total
log payload. Windows record access failures are recorded rather than failing the ZIP.
No database, project backup or spreadsheet is included; no upload is performed.

## Acceptance checks before distribution

Silent form (used 2026-12-09, with an isolated `TIMETABLE_DATA_DIRECTORY`):
`Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /DIR="<folder>" /LOG="<existing folder>\log.txt"`
(the log folder must exist). Check: files + `Examples\example-project.db` installed → first run creates the DB with the
example → re-run adds nothing → re-run Setup (update) keeps one uninstall entry and the DB → `unins000.exe`
removes the app and keeps the DB.
Still to do on a target PC or clean VM: interactive Korean wizard, VC++ install branch, upgrade from an older
version, standard (non-admin) account, SmartScreen behavior.

Publishing a remote release is a separate, explicit step; this pipeline only produces local files.
