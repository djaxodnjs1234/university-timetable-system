# Critical visual hierarchy and guidance

1. Replace the static action-guide text with bindable current-state, rationale, and action content.
   Verify: each host can update the guide after selection or state changes without recreating the page.
2. Apply the guide and a single primary decision to project, data-management, readiness, progress,
   candidate comparison, and validation pages. Reduce repeated subtitles and non-decision metrics.
   Verify: empty, selected, blocked, and ready states expose one clear next action.
3. Collapse secondary filters in candidate comparison and validation, and remove raw technical labels
   from list rows where they are not needed to select an item.
   Verify: the default view has only the essential filter controls and no mixed-language severity label.
4. Make visual semantics consistent: reserve lime for primary action/current selection, use neutral
   metadata for recency, and use the shared danger button for destructive actions.
   Verify: no page uses success color for recency or an outline button with ad-hoc error foreground.
5. Remove newly introduced literal spacing/typography where a shared token is available, without
   changing timetable grid, class-card, or timetable-toolbar files/styles.
   Verify: protected timetable files are absent from this task's diff.
6. Build the x64 app and run the data and WPF tests. Record any pre-existing failures separately,
   update the design audit with the remaining capture limitation, and archive this plan when complete.
