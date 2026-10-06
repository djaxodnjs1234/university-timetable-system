# Resource-Based UI Scale

## Goal

Replace the per-element typography walker (endless re-apply loop, compounding shrink)
with shared size resources that are multiplied once, at startup, by a monitor-derived
scale. Window size must never affect text or icon size.

## Design

- `Styles/Sizes.xaml` holds every authored font/icon size (moved from Typography,
  Spacing, Inputs) plus WinUI default font keys and new keys for former literals.
- `App.xaml` merges only `XamlControlsResources` and `Colors.xaml`.
- `UiScale.Initialize(hwnd)` (called in `MainWindow` before the first navigation):
  computes the scale from the monitor's effective width, writes scaled copies of every
  `Sizes.xaml` double into `Application.Resources`, then merges the remaining style
  dictionaries so their `StaticResource` lookups resolve to the scaled values.
- Literal `FontSize` values in XAML use the size resources; code-created text uses
  `UiScale.Font(n)`.
- The scale is fixed per launch (monitor at startup). Moving to another monitor applies
  on the next launch.

## Steps

1. [x] Remove `ResponsiveTypography` and its ShellPage triggers. → verify: no references.
2. [x] Add `Sizes.xaml`, `UiScale`, new App/MainWindow load order. → verify: app starts, styles resolve.
3. [x] Replace XAML literal font/icon sizes with resources. → verify: no literal FontSize left in source XAML.
4. [x] Wrap code-created font sizes with `UiScale.Font`. → verify: grep.
5. [x] Build, test, run app: confirm no repeated work, maximize/restore keeps sizes, lists stable over time.
6. [x] Archive.

## Results

- Tests passed (267). x64 Debug build: 0 warnings, 0 errors.
- App run on 16" 2560x1600 @150%: startup styles resolve; project list and timetable list
  stay the same size after 15–19 s idle (process CPU 0 ms while idle, i.e. no re-apply loop);
  restore 1600x1100 → maximize keeps identical text and icon sizes.
