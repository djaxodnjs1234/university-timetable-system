# Fix WinUI Core User Flow

1. Inspect the existing Login, Shell, route, workspace, solver, Excel, candidate, viewer, and save paths.
   - Verify: identify the existing state and service calls without adding parallel navigation or data layers.
2. Make each active action in the Login-to-save path either execute its existing supported behavior or be disabled with a clear reason.
   - Verify: route buttons use NavigationService and service actions use WorkspaceService/SchedulerAppContext.
3. Correct page-level CTA state and handoffs for readiness, generation, candidate selection, preview, viewing, and persistence.
   - Verify: no selection-dependent action is enabled without its required data.
4. Remove implementation residues that create false affordances and resolve the Release trim warning at its source.
   - Verify: removed the empty co-teaching selection handler and changed saved snapshot deserialization to the generated `SchedulerJsonContext` metadata.
5. Build Debug x64 and Release x64 sequentially.
   - Verify: both completed with zero warnings and zero errors.
