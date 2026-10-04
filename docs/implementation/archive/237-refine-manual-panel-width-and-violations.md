# Refine Manual Tool Width and Violation Accordions

1. Verify the bundled Pretendard regular font resource and apply it explicitly to violation accordion headings and details, increasing both font sizes by four points. Verify: the font file is packaged and the controls reference the app's Pretendard resource.
2. Set a 520 px minimum and 720 px maximum for both tool panels; start each first opening at the minimum. Keep three to five property columns and ensure the minimum width gives each field enough room. Verify: fields fit at minimum width and resizing is bounded.
3. Give violation accordion cards the same rounded border treatment as the block inspector and storage accordions. Verify: expanded violation details remain enclosed by one rounded border.
4. Build the Windows app and run the existing tests. Verify: compilation succeeds and tests pass.
