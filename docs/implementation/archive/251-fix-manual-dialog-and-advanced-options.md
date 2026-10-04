# Fix manual dialog close button and advanced option lists

1. Replace the change-range dialog's icon-only close control with a visible text X button. Verify it remains right-aligned and closes without saving.
2. Exclude the primary professor or room and already added co-teachers or shared rooms from their respective advanced dropdowns. Verify the lists refresh after each addition or removal.
3. Trace the active WinUI block-storage render path and separately identify any legacy storage code. Report the active code path without changing storage behavior.
4. Build the Windows app and run the data test suite. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. Data tests passed (219/219). The active WinUI project contains one storage expander and one staged-card host; the older `StagingDropHost` is in the separate WPF project and is not referenced by the WinUI project.
