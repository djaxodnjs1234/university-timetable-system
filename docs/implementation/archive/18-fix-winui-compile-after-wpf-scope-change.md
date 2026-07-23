# Fix WinUI Compile After WPF Scope Change

## Assumptions
- WPF app and WPF tests are out of scope for this task.
- WinUI should build from `TimetableScheduler\TimetableScheduler.sln`.
- Existing user changes under `wpf/` must not be reverted.

## Steps
1. Reproduce the WinUI-only compile errors.
   - Verify: run `dotnet build TimetableScheduler\TimetableScheduler.sln` and capture the first actionable errors.
2. Identify whether the errors come from WinUI code or project references to deleted/out-of-scope WPF files.
   - Verify: inspect `TimetableScheduler.csproj`, solution references, and changed WinUI files.
3. Apply the smallest WinUI-scoped fix.
   - Verify: no WPF app/test behavior is changed and no deleted WPF files are restored.
4. Rebuild the WinUI solution.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln` passes.
5. Archive this plan after verification.
   - Verify: move this file to `docs/implementation/archive/`.

## Verification Result
- `dotnet build TimetableScheduler\TimetableScheduler.sln` passes with 0 warnings and 0 errors.
- WPF app/test projects were not built or modified.
- Shared non-WPF libraries required by WinUI were restored under `Shared/` and `TimetableScheduler.csproj` now references that path instead of `wpf/`.
