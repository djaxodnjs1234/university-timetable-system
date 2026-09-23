# Audit circular controls and refine input controls

1. Inventory every fixed-size circular or icon-container element and correct actual circles with equal dimensions, half-size radii, centered content, and no parent clipping. Separate workflow step numbers from labels so text cannot overflow. Verify protected timetable visuals are untouched.
2. Inspect the effective AutoSuggestBox styles and template-facing properties. Apply a shared 12px rounded, left-aligned, vertically centered search-field treatment and verify all search boxes inherit it.
3. Show the readiness blocking-count badge only when the blocking count is greater than zero. Verify the count and visibility update together.
4. Compact and restyle the automatic-scheduling input summary as a distinct right-hand panel with controlled height and a gap above manual cross settings.
5. Change timetable-save confirmation to an editable name input. Clarify all generic dropdown defaults and remove rule-category and enabled filters from scheduling rules.
6. Build the x64 WinUI app, run focused tests, record results, and archive this plan.
