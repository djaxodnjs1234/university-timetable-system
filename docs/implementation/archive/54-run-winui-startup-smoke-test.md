# Run WinUI Startup Smoke Test

1. Build the current solution and launch the WinUI application.  
   Verify: the process starts without an unhandled exception or immediate exit.
2. Exercise the initial school-information flow and shell navigation where automation is available.  
   Verify: the app reaches the main shell after valid one-time input.
3. Record the result and archive this plan.  
   Verify: build/test output and any runtime findings are documented in the handoff.
4. Add a reusable startup smoke-test script.  
   Verify: it builds an isolated x64 executable, verifies the app window remains available, and closes only its own test process.
