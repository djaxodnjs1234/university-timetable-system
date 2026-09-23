# Unify Project Solver Input and Time Preferences

1. Trace project selection, persistence, input editing, and solver/scoring paths.  
   Verify: identify the active project-scoped source for every solver input.
2. Preserve all four professor time preference states through repository, workspace, and UI paths.  
   Verify: round-trip each state and retain it after changing projects.
3. Add one project-scoped scheduler input builder and route automatic scheduling through it.  
   Verify: the solver receives courses, professors, rooms, preferences, and room availability from one build result.
4. Connect hard and soft constraints to the unified input without changing unrelated scheduling flow.  
   Verify: unavailable professor/room times are prohibited; preferred and discouraged times affect relative scoring.
5. Add focused regression coverage, run the relevant test suites, and archive this plan.  
   Verify: new and existing focused tests pass.
