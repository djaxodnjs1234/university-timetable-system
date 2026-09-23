# Embed four-weight typography hierarchy

1. Bundle official Pretendard Bold, Regular, Light, and ExtraLight font faces.
   Verify: all four files are copied to the build output and are referenced by distinct font-family resources.
2. Assign bold, regular, light, and extra-light roles so light plus extra-light text is about 70% of ordinary UI copy.
   Verify: titles/metrics use bold; interactive names use regular; body uses light; explanatory and metadata copy uses extra-light.
3. Make auxiliary guidance text visibly quieter with the lighter face and a more muted foreground.
   Verify: captions and page descriptions use the muted explanatory style.
4. Build the x64 WinUI application and archive this plan.
   Verify: build completes without warnings or errors.
