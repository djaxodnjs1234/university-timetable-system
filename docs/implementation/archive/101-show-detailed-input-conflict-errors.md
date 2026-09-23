# Show Detailed Input Conflict Errors

1. Add reusable validation for fixed course times that conflict with professor or room unavailability.
   - Verify: a conflict message names the course, resource, and weekday/period.
2. Block conflicting saves in course, professor, and room management.
   - Verify: users receive a message dialog before invalid data is persisted.
3. Catch unexpected save errors and show a safe fallback dialog.
   - Verify: exceptions during the affected saves do not close the application.
4. Add validator tests, build, test, and archive the plan.
   - Verify: conflict tests and the full test suite pass.
