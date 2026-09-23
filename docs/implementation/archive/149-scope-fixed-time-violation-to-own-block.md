# Scope Fixed-Time Violation To Its Own Block

## Goal
Show a fixed-time deviation error only on the offending timetable block, not on other courses that share its day and period.

## Plan
1. Trace fixed-time violation data from detection through the unified timetable visual-label mapping.
   - Verify: identify the key currently causing same-slot courses to receive the same error label.
2. Preserve the offending course/block identity when assigning visual labels.
   - Verify: only the moved fixed-time block receives the error badge; other courses in the same slot remain unlabelled.
3. Add regression tests for a shared-slot violation and for a missing fixed-course block.
   - Verify: only the offending block receives an error label, and a missing block does not cause an unrelated course to be labelled.
4. Build and test the affected shared project.
   - Verify: the focused test and `dotnet build Shared\TimetableScheduler.ViewModel\TimetableScheduler.ViewModel.csproj -c Debug --no-restore` succeed.
5. Archive this plan after verification.
   - Verify: this file is moved to `docs/implementation/archive/`.

## Verification
- Passed: `FixedTimeViolation_LabelsOnlyTheFixedCourseBlock` confirms that only the fixed course's block has the `고정시간 이탈` label when another course shares its slot.
- Passed: `FixedTimeViolation_WithoutFixedCourseBlock_DoesNotLabelAnotherCourse` confirms that a missing fixed-course block does not label another course in the same slot.
- Passed: `dotnet test tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj --filter "FullyQualifiedName~FixedTimeViolationVisualTests" --no-restore --logger "console;verbosity=normal"` (2 passed).
- Passed: `dotnet build Shared\TimetableScheduler.ViewModel\TimetableScheduler.ViewModel.csproj -c Debug --no-restore` with zero warnings and errors.
