# UI Workflow Follow-up

## Steps

1. [x] Inspect the affected SVG, checklist, Excel import, scheduling failure, timetable validation, and entity management flows. The calendar icon's optical offset came from the artwork extending farther below and to the right inside its original view box. Verify by tracing the image bounds, XAML, and event handlers.
2. [x] Apply the requested UI text, layout, input, selection, and minimum-window-size changes without changing scheduling rules or stored identifiers. Verify by reviewing affected views and handlers, then search user-facing resources for the retired labels.
3. [x] Run the application test suite and build. All 267 tests passed, and the x64 Debug WinUI app build completed with zero warnings and errors.
4. [x] Move this plan into `docs/implementation/archive/` after implementation and verification are complete.
