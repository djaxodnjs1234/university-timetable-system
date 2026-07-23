# Clean Generated File Tracking

1. Confirm ignore coverage for Visual Studio, .NET build outputs, and generated binaries.
   - Verify: `.gitignore` contains patterns for `.vs`, `bin`, `obj`, WPF generated output, and binary artifacts.
2. Remove already tracked generated files from Git while preserving local source work.
   - Verify: `git status` shows deletions for generated files only and does not revert user source changes.
3. Check remaining tracked generated files.
   - Verify: `git ls-files` no longer lists generated `.vs`, `bin`, `obj`, `.dll`, `.pdb`, `.bin`, `.cache`, or related build artifacts.
4. Archive this plan after verification.
   - Verify: the plan file is moved to `docs/implementation/archive/`.
