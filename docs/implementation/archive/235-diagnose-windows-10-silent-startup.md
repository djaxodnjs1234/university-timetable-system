# Diagnose Windows 10 silent startup

The released app 1.2.4 shows no window on the reported Windows 10 22H2 PC,
build 19045.5965. The supplied crash events locate the repeated access violation
inside RaonSecure TouchEn nxWeb 1.0.1.10. Do not claim a target-PC fix before
updating that component and retesting. Keep all user databases and backups untouched.

1. Inspect deployment prerequisites, native dependencies, early initialization and
   existing startup diagnostics against the declared Windows 10 minimum.
   - Verify: distinguish confirmed defects from hypotheses using source, published
     files and official platform documentation.
2. Reproduce any evidenced startup defect and make the smallest relevant repair;
   improve target-PC diagnostic collection only where existing evidence is missing.
   - Verify: a regression check reproduces the defect before repair, diagnostics
     capture useful early failures without reading project data or uploading files.
3. Run release tests and appropriate build/launch or diagnostic checks with isolated
   data; provide a concrete artifact or instructions for the affected Windows 10 PC.
   - Verify: local checks pass, limitations and remaining target-PC evidence are
     explicit, and user data is preserved. Archive after the scoped work is complete.

## Investigation status

- Confirmed with the user: Windows 10 22H2; no window appears.
- The app and installer declare Windows 10 build 17763 as their minimum, so 22H2
  is above the configured minimum. Both .NET and Windows App SDK are bundled.
- Release 1.2.4 already contains `startup-check.cmd` (installed as `실행점검.cmd`)
  and its Start Menu shortcut. It records Windows/VC++ versions, missing deployment
  files, .NET host startup tracing and the app exit code.
- Windows App SDK automatic initialization occurs before `Program.Main`; the
  existing startup exception handler cannot establish whether that stage failed.
- The previous Windows 11 release checks do not reproduce or resolve this report.
- User-provided `logs.zip` contains `startup-check.txt` and `startup-host.txt`.
  Windows is build 19045.5965 (22H2); VC++ is v14.52.37025.00; no checked payload
  file is missing. The app-local .NET 10.0.16 CoreCLR loads and starts the app.
- Exit code -1073741819 equals 0xC0000005 (access violation). The host trace
  does not identify a failing module or call stack, and does not prove a .NET,
  WinUI, driver or application defect. No application/dependency change is justified yet.
- The existing diagnostic omitted native crash events. Added a standalone CMD
  collector restricted to this executable's Application Error / Windows Error
  Reporting events, and included it in future startup checks and release payloads.
- The collector was validated and supplied; the user returned `startup-crash.txt`.

## Collector verification

- Full Release suite: 456 passed, zero failed/skipped.
- Ran the actual CMD under Windows: successful event query returns 0 and creates
  the report even when this PC has no matching events. Under a restricted process,
  access denial is recorded with exit code 5 rather than concealed.
- Integration fixture returns -1073741819 without triggering a real crash.
  `실행점검.cmd` calls the collector from a Korean install path containing spaces
  and preserves the original application exit code even when collection fails.
- Verified an existing host log and an isolated data sentinel remain unchanged
  by the collector. It neither runs the app nor changes registry settings.
- Release-script syntax and `git diff --check` passed. No new installer was built
  or published; the standalone artifact is
  `artifacts/windows10-startup/실행오류수집.cmd`.
- The host trace alone does not identify the faulting module. The subsequent
  Windows crash events do identify it, as recorded below.

## Target-PC crash events received

- Decoded the user's text using Windows Korean code page 949. All 10 Application
  Error events identify `C:\Program Files\RaonSecure\NxWeb\TENXWGuard64_127.dll`,
  version 1.0.1.10, exception 0xc0000005, offset 0x1274. Ten matching Windows Error
  Reporting entries corroborate the signature; the event query succeeded.
- Samsung's PC software moderator documented that TouchEn nxWeb 1.0.1.10 prevents
  certain Windows apps from launching and recommended 1.0.1.19 or later. A Microsoft
  community report has the identical DLL version, exception code and offset for
  another affected Windows app. See `docs/reports/windows-10-nxweb-startup-diagnosis.md`.
- The evidence supports a TouchEn nxWeb compatibility conflict on this PC;
  changing the app's Windows target or .NET version is not warranted by these logs.
- Provide vendor update/restart/retest guidance. Any managed-PC change belongs
  with its administrator; do not automatically disable security software or alter
  its files, services or registry entries.
- The owner confirmed that removing the security program restored app launch on
  the affected Windows 10 22H2 PC. The diagnostic investigation is complete.
  No application code or installed security component was changed to bypass it.
  Coexistence with an updated nxWeb version has not been tested. Continuing
  automatic logging and release work is tracked in plan 236.
