# UI and Scheduling Workflow Polish

## Plan

1. Update the shell, readiness checklist, input forms, project filters, and navigation focus behavior. Verify the layout contracts and targeted interaction tests.
2. Update scheduling failure and candidate preview flows, including cancellation handling and user-facing status labels. Verify canceled runs are not counted as readiness problems and candidate actions remain usable.
3. Update timetable scrolling, editing feedback, responsive preview sizing, and management-page presentation. Verify relevant navigation, editing, and layout regressions.
4. Update formatted Excel output for grade legends and A4 printing. Verify workbook contents and page setup after adding or changing academic levels.
5. Run the application test suite and build, then move this plan to `docs/implementation/archive/`.

## Verification

- Automated tests cover navigation contracts, selection dismissal without data changes, and the workbook output contract.
- Build the current WinUI solution and run its tests.
- Smoke-test the updated screens and Excel export on Windows.

## Implementation notes

- Plan number 285 was already used by concurrent work; this task uses 287 and preserves those existing changes.
- UI changes are limited to the current WinUI app. Existing scheduling rules and database schema remain unchanged.
- Room type toggles persist immediately without committing a pending capacity edit.
- Canceled runs do not count the cancellation or the synthetic healthy readiness row as an issue. Real run errors and readiness errors/warnings remain visible.
- Explicit entity navigation clears stale search filters, selects the target row, and scrolls it into view.
- New-project drafts preserve whether the user edited the suggested project name.

## Verification results

- Full data/view-model/navigation suite: 267 passed, 0 failed, 0 skipped.
- Added workbook regression opens newly exported files after adding and renaming an academic level. It checks sheet names, the B-column legend, and every timetable sheet's A4 landscape, one-page scaling, and complete print area.
- Added selection regression verifies drag selection dismissal leaves assignments and manual cross links unchanged.
- Windows smoke checks confirmed startup, shell/sidebar spacing, the completed checklist and right-side actions, its full-width Excel button, import-screen navigation, saved-preview resizing, and timetable viewer navigation.
- Viewer dropdown smoke testing found and corrected native ComboBox layout overriding popup placement. Re-testing confirmed the grade list opens below the button and selection updates the timetable.
- Wheel smoke testing confirmed the vertical scrollbar moves from 0 to 312 while horizontal offset stays at 0.
- Validation-report smoke testing confirmed a healthy timetable has no synthetic success row. Generic no-data placeholders revealed by that removal were also hidden.
- Final x64 Debug solution build: 0 warnings, 0 errors. `git diff --check` passed.
- Not manually exercised: all add/save interactions, file drag/drop, candidate generation/cancellation, every entity-focus path, and Excel's own print-preview window. Automated checks and source inspection do not replace those manual interactions.
