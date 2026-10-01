# 215 — Correct Slop UI Audit Findings

## Steps

1. Raise the shared muted text color in both themes and check caption, explanatory,
   table-header, status and timetable label combinations against their actual surfaces.
   **Verify:** every small-text pairing used by the shared styles reaches 4.5:1.
2. Remove implementation-facing copy from help and automatic-scheduling pages.
   **Verify:** the replacement copy describes the current user state or next action.
3. Replace count and file-format badges with ordinary summary text, retaining badges only
   where they communicate a changing state. Make the finalized-timetable action neutral.
   **Verify:** import and export still refresh their summaries after selection changes.
4. Move circular icon and checkbox radii to named shared tokens and replace local border
   literals with the common thin border token.
   **Verify:** remaining local radii are absent from the audited files except values that are
   intentionally component-specific and named by a shared token.
5. Add layout-contract assertions and run the WinUI build and relevant test projects.
   **Verify:** styling and state-summary contracts pass without changing application data or routes.

