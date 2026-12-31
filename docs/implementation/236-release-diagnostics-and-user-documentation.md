# Release diagnostics and user documentation

The owner confirmed that removing TouchEn nxWeb restored launch on the affected
Windows 10 PC. They requested automatic local diagnostic logging, a file users can
give the developer when something fails, a clear README with actual app screenshots
and usage instructions, and publication of the completed release.

Assumptions: users explicitly save/share the diagnostic bundle; no automatic upload
or new messaging service. Preserve databases/backups, record no project contents,
keep logs bounded, and publish the next patch release (1.2.5) on the existing repo.

Added owner requirement: allow Excel export even when timetable validation errors
or staged classes remain; show an explicit warning before proceeding. Keep final
confirmation strict and preserve the existing structural integrity checks on saves.
Verify both saved-timetable and manual-editor export paths, including cancel.

1. Record the confirmed nxWeb outcome and inspect existing diagnostics, settings,
   startup scripts, documentation and release tooling.
   - Verify: distinguish confirmed Windows 10 launch success from broader compatibility
     claims; identify the smallest integration points.
2. Add bounded automatic startup/navigation/error/shutdown logs and diagnostic ZIP
   export in settings, with a standalone collection path when the app cannot start.
   - Verify: regression tests cover retention/rotation, export contents, failures and
     preservation of existing data; native Windows crash events are included when readable.
3. Refresh README, install/use/release guidance and actual app screenshots for 1.2.5.
   - Verify: images come from the real app/example data, links work, and instructions
     match the installed UI and user-controlled sharing workflow.
4. Run the full Release suite, build from the release source and exercise the installed
   app, diagnostics export, first start, update and uninstall with isolated data.
   - Verify: the ZIP is usable by the developer, app/runtime/version match, and install,
     update and uninstall preserve data. Package the installer and checksum.
5. Commit/push the authorized changes, publish 1.2.5 with tested artifacts, verify
   public downloads, document results and archive completed plans.
   - Verify: latest public release and tag point to tested source, artifact hashes match,
     README screenshots render and the working tree is clean.

## Verification before packaging

- Confirmed nxWeb removal restored Windows 10 launch; plan 235 is archived.
- Added 15 regression tests; full Release suite passes 471/471, no skipped tests.
  Tests create actual XLSX files with validation errors or staged classes, preserve
  drafts and keep finalization strict. Diagnostic tests cover concurrent writes,
  rotation/retention, a 32MB bundle cap, exclusion of project files and atomic save failure.
- Release x64 build passed with zero warnings/errors. Isolated startup logs confirm
  data preparation, project-list navigation and window activation.
- README uses three inspected screenshots previously captured from the actual app.
  All relative documentation/image links pass. The updated manual (6 pages) and
  constraints handout (4 pages) were rendered and visually inspected.
- Computer Use permission for this app was denied. No alternate UI automation was
  used; newly added GUI clicks are not claimed as manually tested. Functional CLI,
  build and isolated install/update/export checks are used for this release.
- Packaging, installed-payload checks and publication are in progress.
