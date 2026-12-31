# Architecture

TIMETABLE AI is a .NET 10 WinUI 3 desktop app (unpackaged, self-contained, win-x64) plus shared libraries.
Everything uses one solution: `TimetableScheduler/TimetableScheduler.sln`.

| Project | Role | May depend on |
|---|---|---|
| `Shared/TimetableScheduler.Domain` | Entities (Course, Professor, Room, rules, policy) and pure helpers | nothing |
| `Shared/TimetableScheduler.Solver` | OR-Tools CP-SAT model, diverse candidate generation, `ConflictDetector` | Domain |
| `Shared/TimetableScheduler.Scoring` | Candidate scoring | Domain |
| `Shared/TimetableScheduler.Data` | SQLite/Dapper repository, schema + migrations, project import/export, Excel | Domain |
| `Shared/TimetableScheduler.ViewModel` | Workspace service, page/editor view models, validators | the four above |
| `TimetableScheduler` | WinUI views, dialogs, navigation, DI composition (`Services/SchedulerAppContext.cs`) | all |
| `tests/TimetableScheduler.Data.Tests` | xUnit 2 tests for all Shared libraries, incl. `ArchitectureTests` | Shared |
| `scripts/ReleaseExample` | Console tool that creates/verifies the bundled example DB | Data, ViewModel |
| `scripts/Diagnostics` | Independent diagnostic ZIP collector, usable without WinUI startup | linked dependency-free app diagnostic files |

## Enforced rules (`ArchitectureTests.cs`, ArchUnitNET)

- Domain depends on no other project layer; Solver/Scoring do not touch storage or presentation;
  Data depends only on Domain.
- No Shared assembly references WinUI (`Microsoft.UI`, `Windows.UI`, `Microsoft.Windows`).
- Feature namespaces under `TimetableScheduler.ViewModel.*` have no cycles. The root namespace
  (DI registration) may reference its children.

## Runtime flow

1. `SchedulerAppServices.Configure` resolves the DB path, opens/migrates it (`EnsureCreated`), provisions the
   example once (`ProvisionExampleProject`), then builds the DI container.
2. `MainWindow.RootFrame_Loaded` shows the school dialog if needed, then the guided tour if due
   (`Tutorial/GuidedTourOverlay` on top of `ShellPage`; steps in `Tutorial/GuidedTour`).
3. Pages talk to `WorkspaceService` (current project data + saved timetables). Solver runs through `SolverService`.
4. `AppDiagnostics` records bounded session/navigation/error logs through `AppDiagnosticLog`.
   Settings and the standalone `TimetableDiagnostics.exe` share the ZIP builder and
   scoped `WindowsCrashEvents` query. Diagnostic bundles are saved locally for users
   to share; they never include project databases or upload themselves.

## Conventions

- Course/Professor/Room/CrossGroup/RetakeScenario have `Clone()`; `AppData.DeepCopy()` copies a whole input.
  Use them instead of private copy helpers.
- Validation lives in `Solver/ConflictDetector.cs` (hard constraints HC-xx) and
  `ViewModel/TimetableValidator.cs`. HC-02 compares course objects, not assignment rows, so a multi-room course is one class.
