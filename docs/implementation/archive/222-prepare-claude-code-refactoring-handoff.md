# Prepare Claude Code Refactoring Handoff

Scope: Produce a complete delegation prompt. Do not implement cleanup, refactoring, installer, sample-data, or tutorial changes.

1. Confirm repository constraints and existing release, example-data, and onboarding entry points.
   - Verify: Reference actual project files and preserve the existing worktree changes.
2. Verify command-line analysis, architecture testing, GUI installer tooling, and official Seoul National University sources.
   - Verify: Use primary documentation and distinguish analysis tools from automatic code transformations.
3. Write a self-contained Korean handoff prompt covering cleanup, structural refactoring, LLM documentation, installer, realistic example database, first-run seeding, and skippable tutorial.
   - Verify: Include scoped deletion evidence, existing-data preservation, phased checks, concrete deliverables, and acceptance criteria for every user requirement.
4. Check the prompt and archive this plan.
   - Verify: Validate links and local references, run document/diff checks, and report that application tests were not run because this task only prepares instructions.

## Outcome

- Created `docs/claude-code-refactoring-handoff.md` as the complete Korean task specification for Claude Code.
- Selected ReSharper CLI InspectCode for analysis, ArchUnitNET with the existing xUnit generation for architecture tests, and Inno Setup for a Windows GUI installer. Verified capabilities through primary documentation; did not install any tools.
- Verified official SNU CSE faculty and undergraduate-course pages. The prompt requires existing timetable hours/block structures, documented public-name mappings, generic fictional rooms, and validated saved timetables.
- Confirmed that the current example generator enforces synthetic professor names and that this validation must be intentionally updated for the requested sample data.
- Included evidence-based deletion, preservation of existing edits/data, minimal structural changes, concise LLM documentation, first-run example provisioning, duplicate prevention, skippable/replayable tutorials, installer lifecycle checks, and explicit completion criteria.
- Automated document checks passed for 15 required markers, paired code fences, and five existing repository entry points. `git diff --check` passed.
- No application code was changed and application tests were not run. The installer, tutorial, example database changes, and cleanup remain implementation work delegated by the prompt.
