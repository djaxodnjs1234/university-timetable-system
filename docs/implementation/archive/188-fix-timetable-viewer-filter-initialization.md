# Fix timetable viewer filter initialization

1. Guard the shared filter selection handler until the timetable viewer page has completed XAML initialization. Verify the filter button and timetable rendering are not accessed during `InitializeComponent`.
2. Add a source contract regression test that requires the readiness guard to run before the filter button update. Verify the test fails if the guard is removed or moved after the update.
3. Run the existing test suite and build the WinUI x64 project. Verify the viewer compiles and existing behavior remains intact.
4. Archive this plan after all available verification succeeds.
