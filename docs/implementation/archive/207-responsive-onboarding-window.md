# Responsive onboarding window

1. Wrap the onboarding content in a bordered dialog frame so the modal reads as a window.  
   Verify: the title and form are enclosed in a distinct surface with a visible boundary.
2. Resize the frame from the current XamlRoot width and reduce padding/actions at compact widths.  
   Verify: no horizontal overflow occurs on narrow windows; actions stack when required.
3. Preserve the reference typography and existing validation behavior.  
   Verify: the title remains Wanted Sans and all other content remains Pretendard-based.
4. Build x64 WinUI.  
   Verify: build completes without errors.
