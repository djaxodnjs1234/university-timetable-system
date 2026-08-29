# Suggest project names and restore finalized collection navigation

1. Move automatic numeric project-name suffixing from creation time to the new-project default-name suggestion.  
   Verify: the form shows the available name before saving and an explicitly duplicated submitted name is rejected.
2. Make the finalized-collection breadcrumb reopen the finalized collection request.  
   Verify: clicking `확정 시간표 모아보기` preserves collection mode.
3. Add focused regression coverage and run tests plus a Debug x64 build.  
   Verify: all tests pass and the WinUI project builds without warnings.
