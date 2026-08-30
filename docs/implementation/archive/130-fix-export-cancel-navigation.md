# Fix Export Cancel Navigation

1. Remove the duplicate generic cancel navigation attached to Export.
   - Verify: Export's page-specific cancellation handler is the only handler that changes routes.
2. Retain collection-list return for finalized collection and back return for ordinary projects.
   - Verify: each mode returns to its correct prior destination.
3. Add regression coverage and run tests plus the WinUI x64 Debug build.
   - Verify: tests pass and the build has no warnings or errors.
