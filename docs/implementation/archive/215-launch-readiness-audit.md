# Launch Readiness Audit

Scope: Assess the current Windows desktop application for use by professors and teaching assistants. This is a review; do not modify application behavior. Distinguish confirmed defects, missing release evidence, and requirements conditional on shared use.

1. Inspect application architecture, packaging, persistence, backup/restore, scheduling, validation, and user guidance.
   - Verify: record concrete source locations and follow affected execution paths.
2. Run the relevant existing automated tests and a Release build.
   - Verify: record actual results and any environmental limitations; do not substitute historical checks for current evidence.
3. Report launch blockers, priorities, and acceptance criteria in Korean.
   - Verify: recommendations fit the current delivery model and distinguish verified behavior from untested deployment and real-data scenarios.
4. Archive this plan after the assessment is complete.
   - Verify: only the audit plan is added; application source remains unchanged.

## Completed assessment (2026-12-08)

The user confirmed separate Windows installations and file exchange. They expect whole-project exchange between PCs. This expectation is not implemented by the current backup workflow.

### Verification performed

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj -c Release`: 201 passed, 0 failed, 0 skipped.
- `dotnet build TimetableScheduler/TimetableScheduler.sln -c Release -p:Platform=x64 --no-restore`: succeeded, 0 warnings, 0 errors.
- `dotnet publish TimetableScheduler/TimetableScheduler.csproj -c Release -p:Platform=x64 -p:PublishProfile=win-x64 -o artifacts/launch-audit-215/publish`: succeeded, but generated 531 IL2026, 1 IL2059, and 2 IL2104 warning occurrences.
- An isolated console harness successfully created a new database using ordinary build assemblies. Repeating the same call with the published Data, Domain, Dapper, and Microsoft.Data.Sqlite assemblies failed in `SqliteRepository.MigrateToProjectFoundation`: `Must add values for the following parameters: @Id, @Name`. This verifies a published-component defect, not a clean-PC GUI installation test.
- Isolated functional probes reproduced the following:
  - Importing a non-SQLite `.db` file threw `SqliteException` after replacing the existing database. The original database hash was not preserved.
  - A project containing a course accepted and finalized a timetable with no assignments; the common validator reported zero errors.
  - An 80-student course in a 20-seat room passed the common validator and was saved and finalized.
  - Importing another workspace's backup removed the recipient's existing project; only the sender's project remained.
  - An Excel row containing 2 credits and three scheduled periods imported as `HoursPerWeek = 2`.

All probes used newly created temporary databases. Existing application data was not opened or changed. Diagnostic artifacts were moved out of the repository to:

`C:\Users\djaxo\AppData\Local\Temp\university-timetable-launch-audit-215-15e1c6fdcc734c5882052db07abca2b9`

This directory contains `functional-probe.json`, `published-component-probe.txt`, `publish.log`, `launch-audit-tests.trx`, probe source, and the temporary published output.

### Findings and acceptance criteria

1. **Blocker: published components fail on a new database.** Release publishing enables trimming, while repository parameter binding and JSON use reflection/dynamic access. Disable trimming for the initial release or preserve and verify the required members. Acceptance: the actual published app starts on a clean supported Windows PC and completes create/import/schedule/edit/save/restart/export/backup/restore.
   - Evidence: `TimetableScheduler/TimetableScheduler.csproj:78`, `Shared/TimetableScheduler.Data/SqliteRepository.cs`, and the controlled component probe above.
2. **Required for the intended workflow: project file exchange is absent.** Project-scoped storage and same-database cloning exist. `ExportDatabase` and `ImportDatabase` transfer and replace the entire database; they are not project-scoped. New project methods are blank, duplicate an existing local project, or import course data from Excel.
   - Evidence: `WorkspaceService.cs:329`, `WorkspaceService.cs:384`, `WorkspaceService.cs:401`, `NewProjectMethodPage.xaml.cs:10`, `BackupRestorePage.xaml:26`, `SqliteRepository.cs:57`.
   - Acceptance: export only selected project data, import it as an independent project without changing other projects or local school/contact settings, preserve required project-owned entities and relationships, detect incompatible/corrupt files before committing, and explicitly handle reimporting an already-existing project.
3. **Blocker: failed restore destroys the previous database.** `ReplaceWith` overwrites the original before `EnsureCreated` validates the source. Stage and validate the incoming file first, make a recovery backup, and replace only after successful checks. Use SQLite's consistent database backup mechanism instead of copying only the primary file while WAL activity may exist.
   - Evidence: `SqliteRepository.cs:57-67`, WAL configuration at lines 81 and 109, functional probe above.
   - Acceptance: malformed, incompatible, and interrupted imports leave the original workspace usable and unchanged; restore tests include corrupt sources, not only successful round trips.
4. **Blocker: final validation misses completeness and room capacity.** Common save/finalize validation reports no errors for omitted courses and capacity overflow. Some manual editing paths separately block staged blocks; that does not establish completeness in the shared validator. Define which input version a saved timetable must satisfy and validate all required course hours, references, and room capacities against it.
   - Evidence: `TimetableValidator.cs:14`, `WorkspaceService.cs:113`, `WorkspaceService.cs:172`, and functional probes above.
   - Acceptance: incomplete or over-capacity timetables cannot be marked final; deliberate drafts can be distinguished from final timetables if required.
5. **Data correctness: Excel credits are treated as weekly teaching hours.** Courses with different credit and contact-hour values import incorrectly. Establish the supported workbook format and derive/import weekly hours explicitly, with a sample template and Korean row-level error messages.
   - Evidence: `XlsxLoader.cs:92`, `XlsxLoader.cs:103`, `XlsxLoader.cs:146`, and the 2-credit/3-period probe.
   - Acceptance: a practical course with 2 credits and 3 teaching periods retains three periods through import, scheduling, saving, and export.
6. **Data preservation during installation and updates needs a policy.** Active storage is under the executable's `data` directory. An ordinary protected install location may be unwritable; replacing or removing an application directory may lose its data. Previous Documents storage is moved with overwrite enabled. Keep project data outside replaceable application files or document and enforce a writable portable distribution, and migrate without silently overwriting newer data.
   - Evidence: `SchedulerAppContext.cs:536-562`.
   - Acceptance: standard-user installation and version upgrades preserve existing work without requiring administrator mode for normal editing.
7. **Editing recovery and support need hardening.** Navigation has unsaved-change prompts, but no native window-close handler or persisted editing draft was found. Error handling reports messages but does not persist diagnostic details. Help lists a GitHub noreply address and hardcoded versions.
   - Evidence: `MainWindow.xaml.cs`, `ShellPage.xaml.cs:228`, `App.xaml.cs:35`, `HelpPage.xaml:47-53`.
   - Acceptance: closing during editing warns or recovers changes; users can provide app version and an error record through a working support channel.
8. **Release delivery and supported dependencies remain unverified.** The x64 publish profile bundles .NET, but does not explicitly bundle Windows App SDK. A clean-PC runtime/installer/update test remains necessary. The app targets .NET 8 and pins a .NET 9 SDK; both reached Microsoft end of support on 2026-11-10. Plan a compatible move to supported .NET, such as .NET 10, before formal release.
   - Evidence: `TimetableScheduler.csproj:4`, `global.json`, `Properties/PublishProfiles/win-x64.pubxml`.
   - Official references: https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/ and https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps . SQLite backup guidance: https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/backup .

### Remaining release evidence

No clean Windows installation, actual published WinUI end-to-end UI test, real department-scale performance run, or professor/assistant acceptance session was performed in this audit. Before release, perform a two-PC project-transfer round trip with unrelated projects present on the receiving PC, plus one real semester workflow and an update/restore drill. This assessment does not claim those checks have passed.

Application source was not modified. The assessment is complete and this plan is archived.
