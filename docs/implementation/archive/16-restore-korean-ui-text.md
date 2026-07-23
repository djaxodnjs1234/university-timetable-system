# Restore Korean UI Text

1. Find user-visible English text in changed WinUI pages and shared controls.
   - Verify: search XAML and page code-behind for English labels, titles, descriptions, placeholders, and button text.
2. Replace the user-visible English text with Korean equivalents while preserving bindings, names, and layout.
   - Verify: changed files keep the same controls and event handlers.
3. Build or run the closest available verification for the WinUI project.
   - Verify: `dotnet build` succeeds, or any failure is confirmed unrelated to the text-only changes.
4. Archive this plan after verification.
   - Verify: the plan file is moved to `docs/implementation/archive/`.
