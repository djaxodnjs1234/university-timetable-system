# Add general-menu action guidance

1. Add one reusable, visually subordinate action-guidance control for the current task and next safe action.  
   Verify: it has no commands or state mutation and uses the shared control-surface style.
2. Place the guidance under the header on project, data-management, rules, history, settings, help, and backup routes.  
   Verify: every message names an existing action and does not introduce a workflow or synthetic status.
3. Build and run regression checks, then confirm timetable-internal sources are absent from this task's diff.  
   Verify: primary actions remain reachable and existing known test failures are reported separately.
