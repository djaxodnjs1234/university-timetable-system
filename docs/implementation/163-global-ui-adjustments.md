# 163 — Global UI adjustments

Five app-wide requests after the screen-by-screen rebuild (plan 162).

## 1. No subtitle under the page title

`PageHeader` no longer renders a description. The `Description` property is gone and the
attribute was stripped from all 26 `<c:PageHeader />` usages.

`TimetableViewerPage` wrote live metrics into that slot, which is not guidance text, so the line
moved into the viewer's toolbar card as `ViewerSummaryText`:
`최근 편집 일시 … · 수업 N개 · 오류 N건 · 경고 N건`.
`SavedTimetableListHidesEditTimeAndKeepsTheDefaultLatestFirstOrder` pins that this line lives in
the viewer, so the assertion was extended to name its new home.

Left alone, because they are not the page title's subtitle:
- `DataPanel` card descriptions;
- `SavedTimetablePage`'s `현재 프로젝트: …` caption;
- the project context line on `SemesterSettingsPage`.

## 2. Severity dropped from the rules screen

The screen showed 유형 (Hard/Soft/Policy) and 심각도 (오류/선호/정책) side by side, the second
derived one-for-one from the first. 심각도 is gone from the table column, the filter bar, the
detail panel, and from `RuleDisplayRow` (including its `SearchText`).
`SidebarAndRuleFiltersHaveClearSectionsAndLabels` pinned the five filter labels; it now pins four.

## 3. Icons two points smaller

Every `FontIcon` size dropped by 2 (16→14, 18→16, 20→18, 22→20, 24→22, 26→24, 28→26), including
`NavigationIconStyle`, the `EmptyState` glyph and the checklist markers built in
`ProjectReadinessPage`. Three contract assertions pinned specific icon sizes and were updated.

## 4. Buttons are rounded rectangles

`PrimaryButtonStyle` (which every text button inherits) and `IconButtonStyle` moved from
`RadiusPill` (999) to `RadiusButton` (10). Badges followed in section 6.

## 5. Pretendard

Two things were wrong and both had to be fixed.

**The font reference never resolved.** A font-file URI does not load in an unpackaged WinUI 3
app: `ms-appx:///Assets/Fonts/Pretendard-Regular.otf#Pretendard` and the exe-relative
`/Assets/Fonts/Pretendard-Regular.otf#Pretendard` both render pixel-identical to a deliberately
nonexistent family name. `Services/AppFonts.cs` now registers every file under `Assets/Fonts`
with `AddFontResourceExW(..., FR_PRIVATE)` from the `App` constructor, before
`InitializeComponent`, and `AppFontFamily` is the plain family name `Pretendard`.

**Nothing was picking the resource up anyway.** Every text element in this app uses a keyed
style, and in XAML a keyed style *replaces* the implicit one rather than adding to it, so the
`FontFamily` setter on the implicit `<Style TargetType="TextBlock">` reached nothing. Proven by
setting the implicit style to `Comic Sans MS`: zero pixels changed. The keyed styles now derive
from a new `AppTextBaseStyle` that carries the font, and `ContentControlThemeFontFamily` is
overridden so buttons, combo boxes and text boxes follow too.

Verified by pixel diff, not by eye: with the font registered, the page title differs from the
fallback baseline in 8016 pixels; before the fix it differed in 0.

Only the regular weight ships. The SemiBold file declares its own family name, so a single
`Pretendard` reference could never select it; the ~44 `FontWeight="SemiBold"` sites are
synthesised by DirectWrite from the regular face. `Assets/Fonts/README.txt` records this and
notes that redistribution must ship the upstream `OFL.txt`, which is not in the repo yet.

`CodeTextStyle` still asks for `Cascadia Mono`. It is monospace on purpose and is currently
referenced by nothing, so it was left as is.

## 6. Every remaining oval is a rounded rectangle

The `RadiusPill` token (999) is gone. What still used it or an equivalent circle:

- status badges (`StatusBadgeBorderStyle`) -> `RadiusSmall`;
- the four step badges in `StepIndicator` -> 10;
- the 72px icon circles in `EmptyState` and the project preview -> 20;
- the numbered step markers in the help article -> 8;
- the checklist marker in `ProjectReadinessPage` -> 8.

`ProgressRing` stays round; it is a spinner, not a shape choice.

## Verification

```powershell
dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64
dotnet test tests/TimetableScheduler.Data.Tests
dotnet test wpf/TimetableScheduler.Wpf.Tests
```

Build clean. Data.Tests 192 of 194, Wpf.Tests 59 of 60 - the same three pre-existing failures as
before this change (timetable default name, manual-cross layout, WPF grid rendering). Seven
contract assertions were updated to the new markup and four added for the font wiring; none were
deleted.

Checked in the running app on the project list, readiness checklist, rules screen, timetable list
and viewer.
