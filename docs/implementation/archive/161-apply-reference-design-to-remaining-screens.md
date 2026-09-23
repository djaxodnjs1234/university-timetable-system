# 161 — Apply the reference design to the remaining screens

## Context

Plan 160 built the token layer (light + dark), restyled the shell, and converted three core
screens (ProjectList / CourseManagement / SavedTimetable). Because pages consume tokens by key,
the other ~20 screens already inherit the new palette, radii and button shapes. What they do
*not* have is the structural work that was done by hand on the three core screens, plus three
groups of leftovers that plan 160 explicitly deferred.

This plan finishes those.

## Scope

### A. Dead page chrome (12 pages)

`AppTitleBar` owns the breadcrumb and the step indicator. These pages still carry
`<c:AppBreadcrumb Visibility="Collapsed" />` and/or `<c:StepIndicator Visibility="Collapsed" />`
plus the now-empty grid rows they occupied:

AutoScheduleFailure, AutoScheduleProgress, AutoScheduleSettings, Export, ManualEdit,
ProfessorManagement, ProjectReadiness, ReadinessIssues, RoomManagement, SchedulingRules,
TimetableViewer, ValidationReport.

Remove the elements, drop the freed `RowDefinition`s, and renumber the remaining `Grid.Row`
attachments. Row renumbering is the only risky part — verify each page still lays out.

**verify** — build, then open each page in the app and confirm nothing is clipped or overlapping.

### B. Page titles and descriptions

- **No `PageHeader` at all**: `ProfessorManagementPage`, `RoomManagementPage`,
  `SolutionPreviewPage`. Add one in the title-with-actions row, matching
  `CourseManagementPage`; for the two management pages the 추가 button moves up into that row
  as the lime CTA, leaving the floating pair with only the creation-flow 완료 button.
  (`SchoolOnboardingPage` is a centred modal and stays as it is.)
- **Descriptions**: an initial survey suggested 11 pages were missing one, but that grep only
  matched `Description=` on the same line as `<c:PageHeader`. Re-checking whole elements shows
  **every** existing `PageHeader` already passes a description — they simply were not rendered
  before plan 160 fixed the control. No page text needs to be written.

**verify** — each page shows title + subtitle; no empty gap where a description is absent.

### C. Inset spec blocks → `InsetSurfaceStyle` (15 copies)

Plan 160 added `InsetSurfaceStyle` to `Styles/Cards.xaml` (filled, borderless, radius 12) but
only the three core screens use it. The literal
`Background="{ThemeResource SurfaceSubtleBrush}" BorderBrush="{ThemeResource BorderSubtleBrush}"
BorderThickness="{StaticResource BorderThicknessThin}"` shape is still copied in:
AutoScheduleFailure, AutoScheduleProgress, ProfessorManagement, ReadinessIssues (×2),
RoomManagement, SchedulingRules (×2), SemesterSettings, SolutionComparison (×2),
SolutionPreview, ValidationReport (×2), and `Controls/InspectorPanel.xaml`.

Replace each with `Style="{StaticResource InsetSurfaceStyle}"`.

**verify** — those blocks lose their hairline border and pick up the larger radius, in both themes.

### D. Remaining hardcoded colors

`Views/Pages/ManualEditPage.xaml.cs` (8) and `Controls/TimeSlotPickerControl.xaml.cs` (7) still
call `Color.FromArgb` directly, so they will not follow a theme switch. Route them through
`ThemeBrushes.Get` against existing palette keys, and re-apply on `ActualThemeChanged` using each
type's existing rebuild method — the same treatment `RealTimetableGrid` got in plan 160.

The 5 remaining `Color.FromArgb` calls in `RealTimetableGrid.xaml.cs` are colour *math*
(blend/dim helpers and a fallback) operating on theme-resolved inputs; they stay.

**verify** — open 수동 편집 in dark mode; the staged-block list and slot picker follow the theme.

## Verification

```powershell
dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug
dotnet test tests/TimetableScheduler.Data.Tests
dotnet test wpf/TimetableScheduler.Wpf.Tests
```

Contract tests pin some of the strings being edited; update the pinned assertions rather than
reverting the change.

Known pre-existing failures, unrelated to this work and carried over from plans 159/160:
timetable default name in `SchedulerAppContext`, manual-cross layout in `AutoScheduleSettingsPage`,
and WPF `ResultsViewTests` grid rendering.

`SchedulingRunPersistenceTests.LatestRun_IsProjectScoped` failed once here and passed in isolation
and on two clean re-runs. It reads the real workspace database, so running the app during
verification perturbs it — it is order/state dependent, not a regression from this work.

Then run the app and walk every restyled page in light and dark, watching for clipped layouts
from the row renumbering in step A and for any surface that stays light in dark mode.

## Out of scope

- `Tables.xaml` (6 unused styles while each page hand-rolls its list rows) and the unused
  `SearchFilterBar` / `InspectorPanel` controls — consolidating those is a refactor, not a restyle.
- The `Eyebrow` property every page passes and no control renders.

## Follow-up found during implementation

Making `SearchFilterBarBorderStyle` transparent (plan 160) is wrong for pages that place the
filter bar directly on the canvas rather than inside a card: the filled inputs are `#F7F7F0`
against a `#F7F7F2` canvas and effectively disappear. The style keeps a surface again, which
reads correctly in both placements.
