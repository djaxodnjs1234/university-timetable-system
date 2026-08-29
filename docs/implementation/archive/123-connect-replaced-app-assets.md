# Connect Replaced Application Assets

1. Compare the replaced asset files with project and package manifest references.
   - Verify: every declared logo resolves through the existing scale-qualified asset names.
2. Regenerate the executable icon from the new high-resolution application image.
   - Verify: the ICO contains standard Windows icon sizes and the project still references it.
3. Build the WinUI x64 Debug target and archive this plan.
   - Verify: build completes with zero errors and warnings.

