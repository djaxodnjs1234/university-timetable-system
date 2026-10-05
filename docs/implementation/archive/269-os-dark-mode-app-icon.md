# 269 - Follow Windows dark mode with a white window icon

## Goal
When Windows mode (taskbar theme) is dark, the running WinUI window uses a white variant of
`Assets/app.ico`; it switches back when Windows mode is light, without restart.
Scope: WinUI app only. Exe/shortcut/pinned icons stay `app.ico` (embedded at build time).

## Steps
1. Generate `TimetableScheduler/Assets/app-dark.ico` from `app.ico` (RGB -> white, keep alpha);
   add it as Content in `TimetableScheduler.csproj`.
   → verify: file exists in build output `Assets/`.
2. `AppAppearanceSettings.IsWindowsThemeDark()` reads
   `HKCU\...\Themes\Personalize\SystemUsesLightTheme` (0 = dark; missing/error = light).
   → verify: matches Settings > Colors > Windows mode.
3. `MainWindow.ApplyWindowIcon()` picks the icon by `IsWindowsThemeDark()`; subscribe to
   `UISettings.ColorValuesChanged` → `DispatcherQueue.TryEnqueue(ApplyWindowIcon)`; unsubscribe on `Closed`.
   → verify: build succeeds.
4. Add policy to `docs/policies/current-policy.md`.
   → verify: policy entry present.

## Test
- Build WinUI project, run `tests/` suites.
- Run app, toggle Windows mode light/dark → window/taskbar icon follows.
