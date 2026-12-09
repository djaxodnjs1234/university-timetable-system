# Beginner Installation Guide and Release Review

Scope: evaluate distribution readiness honestly, provide a four-step beginner workflow and a synthetic example project, and publish a reviewable release for professors and teaching assistants without developer tools. The user explicitly requested real service distribution on 2026-12-09.

1. Inspect the actual ZIP, runtime configuration, native prerequisites and existing acceptance evidence.
   - Verify: required runtime/native files are present; distinguish verified local operation from untested clean-PC installation and two-PC transfer. Check official prerequisite documentation when needed.
2. Rewrite README with beginner installation and first-workflow instructions first, retain developer setup separately, and supply a plain-text start guide inside the ZIP.
   - Verify: no build/SDK requirement is imposed on end users; real control names, independent project import, data preservation, update and troubleshooting instructions are clear.
3. Include a synthetic, populated example project exported through the application's project-transfer API and the officially signed Visual C++ prerequisite installer. Update packaging and regenerate the release ZIP.
   - Verify: fresh publish/test succeeds, packaged instructions match source, only the intended example database is included, the PDF manual is included, and the prerequisite signature is valid.
4. Verify example import into an isolated receiver twice, generation and saved-timetable validation, existing-project preservation, and release ZIP contents/checksums.
   - Verify: example has useful input and saved placements; imports add independent projects; source and receiver data are preserved. Do not claim a second physical PC was tested.
5. Commit only release-related code, tests and documentation, then publish the versioned GitHub release with ZIP/checksum assets.
   - Verify: the release download is accessible and asset hashes match. Archive this plan after verification and report any remaining real-PC acceptance checks honestly.

## Verification results before publication

- README now starts with end-user download/install instructions, a four-step workflow, example import, updates/data preservation and troubleshooting. Developer build instructions are last. A plain-text start guide and the detailed guide repeat the same four steps.
- Added a reproducible synthetic 2026 semester-one project: ten courses, five fictional professors, three rooms and three complete saved timetables with thirty teaching periods each. The generator uses the real solver, saving and project-export APIs.
- The release example verifier imported the shipped file twice into an isolated receiver, preserved an existing project's data and local contact settings, verified all saved timetables, regenerated three candidates and verified export/re-import. Source example bytes were unchanged.
- Release tests: 219 passed, zero failed/skipped. x64 publish succeeded without warnings. Bundled the unchanged officially signed Microsoft Visual C++ x64 installer; signature is Valid / Microsoft Corporation. Added missing Pretendard/Wanted Sans font licenses and dependency license/notice files.
- ZIP verification: 646 entries, 167945046 bytes, CRC verification passed, all guide/example/PDF bytes match their sources, seven-page PDF included, app-local .NET runtime present. The only database is the intended synthetic example under the example directory; no user's working database or sidecars are present.
- ZIP SHA-256: c9199d6e8b6eb313a74dacaea2ec05a1a6cb48dcf6521f649a7d6092e7caf905.
- The newly published app started against an isolated empty data directory and exposed its first-run onboarding controls. Windows then showed the lock screen, so interactive file-picker checks were stopped under Computer Use guidance. Requested unlock; do not claim those checks or a second physical PC passed.
- Existing GitHub repository is private. Keep visibility unchanged; the user authorized distribution, not exposure of all source/history. Publish the release there and offer the local ZIP for direct delivery to recipients without repository access.
