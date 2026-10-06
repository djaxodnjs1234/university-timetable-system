# Manual editor feedback and copy

1. Review the current manual editor validation and click flow, and identify the exact UI surfaces for the requested changes. Verify: existing behavior and relevant tests are located.
2. Show the current number of manual editor violations in a red badge, including a staged-block violation in the visible violation list. Verify: the count and list update when blocks enter or leave storage.
3. Open the block editor when a timetable block is double-clicked. Verify: single selection remains usable and double-click opens the editor for the chosen block.
4. Rename user-facing retake conflict labels to describe the major-course overlap rule. Verify: the affected screens use consistent wording without changing scheduling semantics.
5. Run relevant tests and a WinUI build. Verify: tests and build pass, then archive this plan.

Other requested changes await user clarification about room visibility, selection, professor deactivation behavior, and license-page content.
