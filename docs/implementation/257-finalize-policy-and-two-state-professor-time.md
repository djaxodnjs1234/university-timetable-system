# Finalize policy and professor time states

1. Inventory validation rules, existing policy conflicts, and professor time persistence/scoring paths. Verify: list input and generation checks with evidence and identify every preferred/discouraged use.
2. Replace professor time storage and solver/scoring behavior with available/unavailable only, including safe normalization of legacy values. Verify: old rows become available, new writes reject legacy states, and unavailable still blocks placement.
3. Extend focused tests for input and generation validation, especially crowded grade, fixed-time overlap, narrow professor availability, and lunch rules. Verify: each test asserts the correct stage and outcome.
4. Update the policy document for decided items and leave unanswered choices explicitly open. Verify: each policy has scope, rule, exception, and evidence; no unsupported decision is invented.
5. Run focused and project tests plus the app build, review changes, and archive this plan. Verify: all checks pass and unrelated uncommitted work is preserved.
