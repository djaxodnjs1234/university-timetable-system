# Management selection, professor status, and license information

1. Put the unavailable-room selector in a collapsed expander below the fixed-room selector on course edit. Verify: it expands, edits, and preserves mutual exclusion with fixed rooms.
2. Add persistent active status for professors and a management control to deactivate/reactivate them. On deactivation, clear their primary and coteaching assignments from current project courses and exclude them from new professor selection. Verify: reload, scheduling input, and course references are correct; saved timetable history remains intact.
3. Add checkbox-based deletion to the clarified set of deletable management lists, with action buttons enabled only when items are checked. Verify: detail navigation remains usable and bulk deletion follows existing confirmation and dependency rules.
4. Add a license topic at the bottom of Help using the confirmed application license and third-party information. Verify: displayed terms match repository evidence and the topic renders.
5. Update confirmed product policy IDs and evidence for new behavior. Run relevant tests and WinUI build, then archive this plan.

Step 3 covers project, saved-timetable, course, professor, room, and registered cross-group lists. Step 4 uses the MIT license selected by the user, with 2026 copyright attributed to 엄태원 and 류승빈. Bundled fonts retain their own OFL terms.
The app-wide retake-rule wording also applies to the legacy WPF screen and its user-facing diagnostics.

Verification: 269/269 current Data tests passed; WinUI and WPF builds completed with zero warnings or errors. Targeted WPF wording tests passed (2 ViewModel tests, 14 UI tests). The broader legacy WPF suites reported 72 behavioral failures among 776 ViewModel tests and 11 UI failures before the UI test host stopped; those failures were outside the changed wording paths. License files match the official upstream texts and are present in the WinUI build output; the app MIT license is also present in the WPF build output.
