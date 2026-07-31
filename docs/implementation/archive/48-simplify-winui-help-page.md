# Simplify WinUI Help Page

## Goal
Make the WinUI help page simpler by removing search/category/feedback actions, replacing contact actions with a static email, and preventing the usage guide from shifting layout when details are opened.

## Steps
1. Inspect the current HelpPage XAML and code-behind.
   - Verify: identify all UI elements tied to search, category, feedback, contact buttons, and usage expanders.
2. Replace the help page layout with static, simple sections.
   - Verify: no search/category/feedback/contact buttons remain and the contact area only shows an email.
3. Replace expandable usage items with non-expanding summary text.
   - Verify: opening/closing content is no longer possible, so the page does not jump from expander layout changes.
4. Build and run focused tests.
   - Verify: WinUI solution builds and existing data tests pass.
