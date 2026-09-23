# Remove common action guidance

1. Remove every `ActionGuide` instance from page layouts.
   Verify: no page renders the current-state/next-action strip.
2. Remove the unused ActionGuide control and page code that updates it.
   Verify: no ActionGuide references remain and the WinUI project compiles.
3. Build the x64 WinUI application and archive this plan.
   Verify: build completes without warnings or errors.
