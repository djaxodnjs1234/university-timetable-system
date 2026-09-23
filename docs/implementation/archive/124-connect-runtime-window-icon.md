# Connect Runtime Window Icon

1. Include the existing application icon in unpackaged WinUI build output.
   - Verify: the icon is copied under the output Assets directory.
2. Assign that icon to MainWindow's AppWindow during construction.
   - Verify: the built application uses the asset for its window and taskbar icon.
3. Build the x64 Debug target and archive this plan.
   - Verify: build succeeds with zero errors and warnings.

