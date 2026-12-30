# Publish the feature audit release

Assumptions: the owner authorizes publishing the current audited bug fixes for testing on another Windows PC. Keep proposed UX and saving-policy changes unchanged until reviewed. Preserve all existing user databases and backups. Use the established release repository and the next available patch version.

1. Review the pending audit changes and existing publishing setup; summarize the owner's review decisions.
   - Verify: release scope matches plan 225, the destination is established, and the patch version is unused.
2. Update the release version and prepare Korean release notes plus a second-PC test checklist.
   - Verify: version references are consistent and the checklist distinguishes completed checks from checks delegated to the owner.
   - Owner follow-up: locate existing constraint documentation and the Windows Programming project report; rewrite README for first-time installers and launch the new app.
   - Verify: provide verified file locations (or clearly report missing documents); README links and menu names match the app; launch against isolated data and inspect the actual window.
3. Run the release pipeline, including the full test suite, example verification, and installer generation; check the published app using isolated data.
   - Verify: tests pass, the installer exists with its checksum, and a startup check does not use the owner's real data.
4. Record the exact source revision and publish the installer and checksum to the established remote release destination.
   - Verify: the public release lists the expected assets and the anonymous download is accessible.
5. Archive this completed plan and report the download link, outstanding review decisions, and second-PC checks.
   - Verify: the final response is self-contained and does not claim the owner's pending PC checks have passed.

## Progress

- Confirmed the existing public destination: `djaxodnjs1234/university-timetable-system`, latest release `v1.2.1`, main at `ab7acb2`. Selected unused patch version `1.2.2`.
- Reviewed the audit changes; retained existing save policies and proposed UX behavior. Added Korean release notes, all review decisions, and a second-PC checklist in `docs/releases/1.2.2.md`.
- Release tests passed: 375 total, no failures or skipped tests. Example creation and verification passed: 33 course sections, 17 professors, 9 rooms; three saved timetables with 101 periods each. Repeated import, regeneration and round-trip preserved existing data.
- Environment: use `C:\Users\djaxo\AppData\Local\Microsoft\dotnet-sdk-10` (SDK 10.0.404) and the existing Inno Setup compiler. Sandboxed LOCALAPPDATA is redirected; explicit tool paths and approved network access are required. Build log: `artifacts/release-1.2.2-build.log`.
- Completed the standard release pipeline and generated the installer/checksum. Launched 1.2.2 on isolated data and inspected its actual onboarding window with Computer Use; left the requested app running for the owner. Real mouse/keyboard and target-PC acceptance remain the owner's checks.
- Rewrote README as numbered download/install/example/use/transfer instructions, corrected the manual-edit save button name against XAML, and verified all eight local documentation links. Located the legacy constraint reference and original Windows Programming final report outside this repository; provide their actual file links in the final response.
- Follow-up: operational school/contact data is stored locally in `AppSettings`. The owner chose private collection rather than public GitHub issues. Recommended an owner-only Google Forms response sheet with response-summary sharing disabled; central collection is not included in 1.2.2 and requires the owner's form URL before integration.
- Installer checks passed in `artifacts/release-1.2.2-installer-qa`: 1.2.1 install, upgrade to 1.2.2, repeat 1.2.2 setup, required installed files/version, exactly one uninstall entry, uninstall removes app/registration and preserves the isolated database. Corrected the QA harness to match Inno's localized DisplayName (`TIMETABLE AI 버전 1.2.2`); no product fix was needed. Logs: `artifacts/release-1.2.2-installer-check.log` and the QA folder.
- Recorded and pushed source commit `26b18bd48fff2144fc9f4c89b68b894cff8abd92`. Rebuilt final payload with that exact SourceRevisionId; app ProductVersion is `1.2.2+26b18bd48fff2144fc9f4c89b68b894cff8abd92`. Bundled example and PDF hashes match the committed files. Keep restore enabled with the explicit .NET 10 SDK: the open Visual Studio instance can replace shared intermediate assets using SDK 9.
- Final installer: 117411069 bytes, SHA-256 `70aaf60632a2c545e6381460d9c40692fe015839303a277698ae8d71961b6c92`. Manifest: `artifacts/release-1.2.2-manifest.json`. Remote release preparation uses the same source commit; upload/publication verification follows.
- Published `https://github.com/djaxodnjs1234/university-timetable-system/releases/tag/v1.2.2` as a normal latest release, targeting exact source `26b18bd48fff2144fc9f4c89b68b894cff8abd92`. Both assets uploaded; remote digest and size match the local manifest.
- Anonymous verification passed: public release/latest APIs, installer byte-range download (HTTP 206, MZ header), identical downloaded checksum, and updated public README. Evidence: `artifacts/release-1.2.2-public-verification.json`. Target-PC checks and private collection integration are explicitly outside the completed checks. Archive this plan; source tag remains on the tested application commit and this follow-up only records documentation/results.
