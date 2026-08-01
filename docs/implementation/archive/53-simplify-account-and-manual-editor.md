# Simplify Account Flow and Manual Timetable Editor

1. Map the saved-timetable, manual-edit, account, notice, and authorization flows.  
   Verify: identify every reachable navigation entry and its view-model/service dependencies.
2. Make a saved timetable open manual editing on double click, and consolidate block add/edit/delete around one editor workflow that supports team teaching and shared rooms.  
   Verify: relevant unit tests cover commands and persisted block data.
3. Remove login, registration, profile, user-authority, and notice UI flows; replace the first-run gate with a one-time school-information notice.  
   Verify: the initial launch flow is reachable without authentication and removed pages have no live navigation paths.
4. Move costly validation and visual updates off the drag hot path, then build and test the affected solution.  
   Verify: drag handlers do constant-time updates only, and the relevant test suite/build passes.
