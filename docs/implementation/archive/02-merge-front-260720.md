# Merge front-260720 PR without build artifacts

1. Create an integration branch from the current `develop`.
   - Verify: `git status --short --branch` shows the new branch and no unrelated changes.
2. Merge the teammate PR branch while preserving source changes.
   - Verify: conflicts are limited to source files or known generated files.
3. Remove build outputs and executable artifacts from the merge result.
   - Verify: `git diff --cached --name-only` contains no `bin/`, `obj/`, `.exe`, `.dll`, or `.pdb` files.
4. Build the project in Debug and Release.
   - Verify: both builds finish with zero errors.
5. Archive this plan.
   - Verify: the active plan file is moved to `docs/implementation/archive/`.
