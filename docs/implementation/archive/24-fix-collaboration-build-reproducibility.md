# Fix Collaboration Build Reproducibility

## Goal

Reduce compile errors that appear when the project is handed to another
collaborator by making the build setup reproducible and documenting the exact
environment required for this WinUI solution.

## Assumptions

- The project currently builds on this machine.
- Other collaborators may be missing SDK/workload requirements or may receive an
  incomplete set of source changes.
- The fix should be repository-level and should not depend on hidden local IDE
  state.

## Plan

1. Inspect project and repository configuration.
   - Check `.gitignore`, solution/project files, SDK requirements, package
     references, generated file tracking, and architecture-specific settings.
   - Verify: identify any setting that can differ between machines.

2. Add or adjust reproducibility files.
   - Add a `global.json` if the repository does not pin the .NET SDK band.
   - Add developer setup/build documentation if the required WinUI environment
     is not stated clearly.
   - Verify: required commands are available from a clean clone perspective.

3. Check for source files that are likely to be missed in handoff.
   - Review untracked files and ignore rules.
   - Verify: source/docs that matter are visible in `git status`.

4. Build and test.
   - Run `dotnet build TimetableScheduler\TimetableScheduler.sln`.
   - Run `dotnet test TimetableScheduler\TimetableScheduler.sln`.
   - Run `git diff --check`.

## Success Criteria

- The repository states the required SDK/build environment.
- Build commands are documented for collaborators.
- No hidden local IDE state is required to compile.
- Local build/test checks pass after the change.

## Implemented

- Added all `Shared` projects to `TimetableScheduler.sln` so collaborators see
  and build the full project graph from the solution.
- Added `global.json` to pin the repository to the .NET 9.0.300 SDK feature
  band with latest feature roll-forward.
- Added a root `README.md` with required tools, restore/build commands, platform
  guidance, and handoff checks.
- Added a minimal `.gitattributes` so Git distinguishes text files from binary
  image assets without forcing noisy line-ending rewrites.

## Verification Result

- `dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64`
  passed with 0 warnings and 0 errors.
- `dotnet test TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64`
  completed successfully.
- `dotnet sln TimetableScheduler\TimetableScheduler.sln list` shows the WinUI
  app plus all five `Shared` projects.
- `git diff --check` passed.
