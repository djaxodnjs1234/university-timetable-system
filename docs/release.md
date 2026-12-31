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

## Inno Setup

Inno Setup 6.7.3, official release `https://github.com/jrsoftware/issrc/releases/download/is-6_7_3/innosetup-6.7.3.exe`
(SHA-256 `9c73c3bae7ed48d44112a0f48e66742c00090bdb5bef71d9d3c056c66e97b732`, signed by Pyrsys B.V.). License: the
Inno Setup license (free, redistribution of produced installers allowed). `ISCC.exe` is searched in `$env:ISCC_PATH`,
`%LOCALAPPDATA%\Programs\Inno Setup 6`, then Program Files. Silent per-user install:
`innosetup-6.7.3.exe /VERYSILENT /CURRENTUSER`.

## Installer behavior

Per-user (no admin), Korean wizard, fixed `AppId` (never change it: updates replace the same app), Start Menu
shortcut, optional desktop shortcut, VC++ x64 runtime installed if missing or older than the bundled Microsoft installer version. This machine-wide prerequisite may require administrator approval. The Start Menu startup-check shortcut records local host startup diagnostics; it does not read databases or upload files.
No `[UninstallDelete]`: databases/backups in `%LOCALAPPDATA%\TimetableScheduler` survive update and uninstall.
**The installer is not code-signed.** Do not describe it as signed unless a certificate is added to the pipeline.

## Acceptance checks before distribution

Silent form (used 2026-12-09, with an isolated `TIMETABLE_DATA_DIRECTORY`):
`Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /DIR="<folder>" /LOG="<existing folder>\log.txt"`
(the log folder must exist). Check: files + `Examples\example-project.db` installed → first run creates the DB with the
example → re-run adds nothing → re-run Setup (update) keeps one uninstall entry and the DB → `unins000.exe`
removes the app and keeps the DB.
Still to do on a target PC or clean VM: interactive Korean wizard, VC++ install branch, upgrade from an older
version, standard (non-admin) account, SmartScreen behavior.

Publishing a remote release is a separate, explicit step; this pipeline only produces local files.
