# Refine finalized collection and workflow layout

1. Separate finalized-collection navigation state from the active project so it cannot affect a later new-project flow.  
   Verify: returning to the project list and creating a project opens an ordinary empty timetable list.
2. Make finalized collection a project-list header action with project-list sidebar visibility and read-only timetable viewer actions.  
   Verify: collection rows can be viewed but cannot be edited, validated, or opened in change history.
3. Correct workflow-only controls, step-header layout, and automatic filter expansion.  
   Verify: controls appear only in their intended workflow contexts and the active step is centered and softly highlighted.
4. Remove room availability editing and adjust preparation/rules/readiness page navigation and scrolling.  
   Verify: room availability UI is absent, readiness completion returns correctly, and long panels scroll internally.
5. Add targeted regression coverage, run all tests and the Debug x64 WinUI build, then archive this plan.  
   Verify: no test or build regressions.
