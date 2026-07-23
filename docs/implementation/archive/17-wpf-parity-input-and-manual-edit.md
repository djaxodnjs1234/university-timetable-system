# WPF Parity for Input Management and Manual Edit

## Assumptions
- The WPF project is the behavioral source of truth for data input and manual edit features.
- The WinUI app should reuse existing shared ViewModel/domain logic instead of duplicating solver or validation logic.
- The existing WinUI navigation/pages should remain intact; changes are scoped to course, professor, room, manual edit, and shared timetable controls as needed.

## Steps
1. Map WPF data input editing behavior to WinUI management pages.
   - Verify: compare exposed course, professor, and room controls against WPF `DataInputView` and build succeeds.
2. Implement course detail editing with WPF-equivalent controls.
   - Verify: course save, cancel, delete, section count, professor dropdowns, block structure, room lists, co-teaching, fixed time, and school-fixed flows call the shared ViewModel commands.
3. Implement professor detail editing with WPF-equivalent unavailable time editing.
   - Verify: professor save, cancel, delete, and unavailable-slot updates call the shared ViewModel commands.
4. Implement room detail editing with WPF-equivalent editable fields.
   - Verify: room save, cancel, delete, lab flag, and capacity updates call the shared ViewModel commands.
5. Upgrade WinUI manual edit to expose WPF-equivalent interaction affordances.
   - Verify: red conflict connectors, red overlays, selected outlines, cross/swap hover badges, drag-drop move/staging, and manual block staging controls are wired to `ManualEditViewModel`.
6. Run project build and available tests.
   - Verify: `dotnet build` for the WinUI app and relevant test suite pass, or any blocker is documented.
7. Archive this plan after verification.
   - Verify: the plan file is moved to `docs/implementation/archive/`.

## Verification Result
- `dotnet build TimetableScheduler\TimetableScheduler.sln` passes with 0 warnings and 0 errors.
- `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj` was run and currently fails in existing WPF/common ViewModel expectations outside the WinUI files changed here.
- `dotnet test wpf\TimetableScheduler.Wpf.Tests\TimetableScheduler.Wpf.Tests.csproj` was run and currently fails during WPF XAML compilation on pre-existing non-public type references outside the WinUI files changed here.
