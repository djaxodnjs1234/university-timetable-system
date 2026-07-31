# Align WinUI Manual Edit With WPF Interactions

## Goal
Bring the WinUI manual edit screen closer to the WPF manual edit screen for drag/drop behavior, validation display rules and text, full validation behavior, primary timetable layout, collapsible side content, and block-style staged timetable storage.

## Plan
1. Compare WPF and WinUI manual edit drag/drop, validation, staged block, and layout code.
   - Verify: identify the WPF event paths and ViewModel properties used by each requested feature.
2. Update WinUI staged blocks to render as timetable-style block cards and support WPF-like drag/drop into the timetable.
   - Verify: staged cards can select, update/delete, and start a drag placement.
3. Align validation surfaces with WPF: red overlay conditions, conflict list text, full validation command, and status text formatting.
   - Verify: WinUI pulls from the same ViewModel properties and command results instead of simplified text.
4. Rework manual edit layout so the timetable is the primary wide surface and right-side tools are collapsed until needed.
   - Verify: the timetable gets the main horizontal space and inspector/conflict/staging sections are available through compact expanders.
5. Build and run available tests, then archive this plan.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln` and available test command complete successfully.
