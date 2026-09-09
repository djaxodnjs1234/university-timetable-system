# Rework Automatic Settings and Manual Cross

1. Move preference conditions into the automatic-scheduling page's right inspector column. Verify: generation settings remain on the left and preference toggles are visible in the inspector.
2. Replace the two manual-Cross course lists with one grade-scoped, multi-select list. Verify: users can select at most two courses and the list scrolls when it is long.
3. Disable incompatible candidates after the first course is selected, while keeping their validation reason available. Verify: only a valid pair enables Cross registration.
4. Place registered Cross entries beside the course selector with deletion below, preserve persistence, and run focused tests plus the app build. Verify: tests and build pass.
