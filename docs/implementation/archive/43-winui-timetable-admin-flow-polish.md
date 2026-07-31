# WinUI timetable and admin flow polish

## Scope and assumptions

- Scope is the WinUI app under `TimetableScheduler/`.
- The `wpf/` folder is reference-only and must not be edited.
- Prefer existing WinUI styles, navigation, and app context services.
- Preserve any pre-existing user changes in the working tree.

## Plan

1. Inspect the timetable viewer, manual edit, export, approval, history, settings, notice, semester, and keyboard shortcut pages.
   - Verify: identify the smallest WinUI files that control each requested behavior.
2. Update timetable viewer layout and sizing.
   - Verify: grade/professor/room/section selectors are left-aligned, timetable cell sizes stay consistent across filter modes, the unified timetable stays visible after switching selections, and zoom labels treat the old 70% size as 100%.
3. Align timetable viewer and manual edit controls.
   - Verify: the control areas are placed consistently without changing WPF code.
4. Connect approval/finalization, change history, and notices using existing navigation/app data patterns.
   - Verify: sidebar/routes/pages expose usable connected actions instead of placeholder-only screens.
5. Trim app settings to necessary features and remove notification UI.
   - Verify: settings no longer advertise unsupported notifications.
6. Validate timetable export behavior and fix WinUI-only issues if found.
   - Verify: export code paths build and have a working file format flow.
7. Normalize horizontal content widths, especially keyboard shortcuts.
   - Verify: pages use the same content width convention.
8. Run the project test/build command and archive this plan when complete.
   - Verify: test/build result is recorded, and this file is moved to `docs/implementation/archive/`.
