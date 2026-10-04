# Refine Manual Block Inspector and Violation Styling

1. Keep the panel minimum at 360 px, make inspector controls shrink within the existing 3–5 column grid, and ensure the grid and accordions stretch to the full available panel width. Verify: narrow and wide panel sizes keep inputs inside the panel and fill the available width.
2. Limit both tool panels to 720 px maximum and open them at the minimum width. Verify: first open starts at 360 px and dragging cannot exceed 720 px.
3. Restyle violation text to 14 pt headings and 12 pt details, remove bold and red emphasis, and color course-specific details by their configured academic-level color. Verify: all violation text uses normal weight, black except grade-colored course details.
4. Set the block storage and inspector headers to muted gray, increase property labels to 12 pt, and right-align the inspector action buttons. Verify: all visible labels and actions match the requested alignment and sizes.
5. Build the Windows app and run the existing tests. Verify: compilation succeeds and tests pass.
