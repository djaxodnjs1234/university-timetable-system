# Fix XAML Parse Navigation Crashes

## Goal

Stop sidebar navigation from crashing when pages are loaded through WinUI XAML parsing.

## Steps

1. Inspect shared page controls used by sidebar destinations.
   - Verify: identify a common control pattern across failing pages.
2. Fix the shared control so nested page content is parsed and hosted safely.
   - Verify: XAML pages using the control compile without parser errors.
3. Build the WinUI project with a temporary output directory.
   - Verify: `dotnet build` completes with zero errors.
4. Remove generated build-cache noise and archive this plan.
   - Verify: `git status --short` only shows intentional source/doc changes.
