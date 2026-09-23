# Isolate finalized collection navigation

1. Prevent ordinary timetable-list navigation from reusing a finalized-collection back-stack entry.  
   Verify: selecting any regular project opens only that project's ordinary timetable list.
2. Present the finalized collection name as the top-level project context while collection mode is active.  
   Verify: the title bar and list caption show `확정 시간표 모아보기`.
3. Add regression coverage and run the full tests and Debug x64 build.  
   Verify: no regression in route reuse or compilation.
