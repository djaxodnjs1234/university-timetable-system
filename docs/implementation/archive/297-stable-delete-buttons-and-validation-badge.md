# Stable selection delete buttons and validation badge

1. Remove selected-count text changes from every checkbox-driven "선택 삭제" button while preserving enabled state and delete behavior. Verify the labels stay fixed as selections change.
2. Overlay a fixed-size red violation badge at the upper-right of the manual editor validation button. Verify the button and toolbar widths remain fixed, three-digit counts fit, and the exact count remains available for larger values.
3. Update the confirmed UI policy with the user's requested presentation details. Build the current app and run the relevant test suite, then archive this plan.

Assumption: The selected count does not need to appear in the delete button; checked rows and the enabled state identify the selection. For counts above 999, show `999+` in the fixed-size badge and the exact count in the button tooltip.

Verified: all 273 data tests passed. The WinUI app built with zero warnings and errors using a separate output directory; the standard output directory was locked by another process. Confirmed no checkbox-driven delete button changes its content, and `git diff --check` passed.
