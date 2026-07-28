# Visual QA and Desktop Design Refinement

1. Inspect the shared resource dictionaries and the running WinUI application at desktop, maximized, and compact sizes.  
   Verify: record concrete visual issues without changing data or workflow contracts.
2. Refine only the shared styles and the pages in the login-to-saved-timetable flow that the visual review identifies.  
   Verify: primary actions, spacing, panels, and timetable readability remain coherent across the flow.
3. Run the app again and re-check the same states, including sidebar layouts and available empty/selected states.  
   Verify: no regression in navigation or selection persistence is visible.
4. Run sequential Debug x64 and Release x64 builds plus diff whitespace validation.  
   Verify: zero errors and warnings, then archive this plan.
