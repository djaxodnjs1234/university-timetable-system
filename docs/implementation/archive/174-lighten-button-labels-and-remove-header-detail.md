# Lighten button labels and remove header detail

1. Set shared button labels to the regular embedded font weight, including selected segmented buttons.
   Verify: primary, accent, secondary, outline, danger, ghost, compact, and segmented button styles inherit regular text.
2. Remove the title-detail line from the shared page header and its default-detail mapping.
   Verify: every PageHeader renders title, optional value, and actions only; no default explanatory subtitle is generated.
3. Build the x64 WinUI application and archive this plan.
   Verify: build completes without warnings or errors.
