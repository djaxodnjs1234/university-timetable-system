# Safe Import, Project Info, Rules, and Navigation

1. Trace Excel import, project metadata, rules, approval, and route usage. Verify: preserve current scheduling flow.
2. Add preview-first transactional Excel import. Verify: parse does not mutate data and failed apply rolls back.
3. Connect project information and read-only rules to persisted/current data. Verify: scoped edits retain project id.
4. Remove approval-only routes and code. Verify: export remains reachable without approval.
5. Run focused tests and archive this plan. Verify: no stale route or transactional regression remains.
