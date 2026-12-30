# Current constraints reference and installation requirements

Assumptions: the owner wants the outstanding review decisions explained, not implemented. There is no verified consolidated constraints reference for the current 1.2.2 app; create one from the active source and clearly distinguish automatic generation, manual editing, saving and finalization. State the actual .NET installation requirements for end users and developers without changing application behavior or rebuilding a release.

1. Inspect active constraint registration, policy values, validation and review items against the current source.
   - Verify: every documented rule and numeric limit has a current source reference; obsolete legacy rules are not described as active.
2. Write a Korean 1.2.2 constraints reference and the decisions/recommendations for the four outstanding review items.
   - Verify: clearly separate implemented behavior from proposals, and link the reference from README.
3. Clarify .NET requirements in README, installation/user guidance and development documentation.
   - Verify: the publish profile and release runtime configuration establish that end users need no separate .NET install; identify the developer SDK requirement and bundled prerequisite behavior.
4. Check documentation links/source references and run the existing test suite; publish documentation and archive this plan.
   - Verify: no application logic or user data changed, tests pass, and the final response links the current reference and explains the actual installation requirements.

## Progress

- Confirmed there was no verified current consolidated reference. Added `docs/constraints.md` for release 1.2.2/source `26b18bd`, covering active hard conditions, exact time/block/lunch values, four soft preferences, failure diagnostics, generation/edit/save/finalization differences, and the four proposed review decisions with recommendations. Existing behavior was not changed.
- Documented the current shared validator's graduate daytime-exception difference as a code-observed limitation, not as an execution-verified fix. Kept proposed save/normalization behavior explicitly separate from implemented behavior.
- README, install guide, user guide and development documentation now distinguish end users (no separate .NET installation; packaged runtime 10.0.15) from developers (.NET 10 SDK Windows x64, 10.0.100 or later 10.0.x; release SDK 10.0.404). Checked the actual release runtime config and both self-contained settings; linked official Microsoft documentation/downloads.
- Documentation checks passed: 49 local links and all 20 active constraint-registration method names. Existing Release suite: 375 passed, zero failed/skipped. Evidence: `artifacts/documentation-227-checks.json` and `artifacts/documentation-227-tests.log`. No application code, data or release assets were modified.
- Published documentation in commit `26db39c`; unauthenticated requests verified the public constraints reference and README installation guidance, including the current-reference link and bundled runtime version. All requested documentation and review explanation work is complete; archive this plan.
