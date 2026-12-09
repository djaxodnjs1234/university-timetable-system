# Research Safe Structural Refactoring

Scope: Research tools and reusable prompts for this repository. Do not change application code or install tools.

1. Inspect project definitions, existing tests, and representative structure.
   - Verify: Identify the current application, shared libraries, and test projects from repository files.
2. Research maintained refactoring and dependency-analysis tools using primary sources.
   - Verify: Confirm each recommended tool's actual capabilities and .NET applicability.
3. Recommend a small-step refactoring sequence and copyable prompts.
   - Verify: Every proposed step preserves behavior and includes a concrete verification check; distinguish observations from unverified concerns.
4. Validate the research artifact and archive this plan.
   - Verify: Check source links and repository references, confirm no application code changes, and report that application tests were not run because no implementation was requested.

## Verified findings

- The current solution uses a .NET 10 WinUI application and Shared Domain, Data, Solver, Scoring, and ViewModel projects. The WPF tree has separate .NET 8 projects; do not assume these are unused or safe to delete.
- ManualEditViewModel.cs has 9,316 total lines, DataInputViewModel.cs has 2,487, and SqliteRepository.cs has 2,477. Size identifies investigation candidates, not proof of a design defect.
- Existing components include ManualCrossManager, InputConflictValidator, and ConflictDetector. Any extraction plan must inspect these before proposing equivalent new classes.
- The current solution and release script use tests/TimetableScheduler.Data.Tests. The solution also contains the Shared projects; a blanket dotnet test command over the WPF tree would verify a different project set.
- Recommend a behavior-preserving sequence: map dependencies and responsibilities; establish relevant behavior tests; extract one cohesive responsibility; build and test; enforce a few confirmed dependency rules.
- The final response provides separate audit-only and single-step implementation prompts. No tools were installed and no application code was changed.

## Primary sources checked

- Visual Studio extraction tools: https://learn.microsoft.com/en-us/visualstudio/ide/reference/refactoring-extract-inline?view=visualstudio
- ReSharper Extract Class: https://www.jetbrains.com/help/resharper/Refactorings__Extract_Class.html
- NDepend architecture analysis: https://www.ndepend.com/docs/improve-code-architecture
- ArchUnitNET dependency tests: https://github.com/TNG/ArchUnitNET
- Superpowers planning, testing, and review workflow: https://github.com/obra/superpowers
- Specific prompts and executable checks: https://code.claude.com/docs/en/best-practices

## Verification outcome

- Confirmed tool capabilities from the primary sources above and checked repository references directly.
- Confirmed that application changes are outside this research request. Application tests and app execution were not performed; no claim of passing application tests is made.
- Archived this research plan after completing the investigation.
