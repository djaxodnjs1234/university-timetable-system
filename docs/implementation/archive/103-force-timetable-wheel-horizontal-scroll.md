# Force timetable wheel horizontal scrolling

1. Move wheel handling to the shared timetable control's routed input path so nested scroll viewers cannot consume it first.
2. Preserve the existing horizontal range calculation and consume the wheel event only when horizontal movement is available.
3. Add a focused regression check, run tests and the WinUI build, then archive this plan.
