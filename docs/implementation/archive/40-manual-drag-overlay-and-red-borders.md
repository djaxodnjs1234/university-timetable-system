# Manual Drag Overlay And Red Borders

1. Locate the WinUI manual edit grid rendering path for drag hover overlays and validation/error borders.
   - Verify: identify the concrete XAML/code-behind elements that draw overlays and red cell outlines.
2. Show the same placement overlay while a timetable block is being dragged.
   - Verify: dragging an internal block updates the target cell hover state using the existing validation rules.
3. Remove red cell border outlines where course blocks are present.
   - Verify: occupied cells no longer render red outline borders, while validation overlay/status messages still remain available.
4. Run build and focused tests.
   - Verify: WinUI solution builds and data tests still pass.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -p:Platform=x64 -p:OutDir=C:\tmp\uts-x64-build\ -clp:ErrorsOnly`
- `dotnet build TimetableScheduler/TimetableScheduler.sln -p:Platform=x86 -clp:ErrorsOnly`
- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --logger "console;verbosity=minimal"`

Note: direct `x64` solution output was locked by a running `TimetableScheduler` process, so the `x64` compile check used a temporary output directory.
