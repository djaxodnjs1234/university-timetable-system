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
- After committing the implementation, rebuilt from release commit 094c7cbef8a027a1384751d51aba9cd714566a2a so the embedded assembly information identifies the distributed source. The complete packaging script also passed under Windows PowerShell 5, with 219 tests passed and the example verification repeated successfully.
- Final ZIP verification: 646 files, 162822150 bytes; every extracted file's bytes match the final publish directory. All guide/example/PDF bytes match their sources, seven-page PDF included, app-local .NET runtime and native solver present. The only database is the intended synthetic example under the example directory; no user's working database or sidecars are present.
- Final ZIP SHA-256: 34e0a95cf942fa617384dd83af30ddd983e010631ce03fbcbcef323810736736.
- The newly published app started against an isolated empty data directory and exposed its first-run onboarding controls. Windows then showed the lock screen, so interactive file-picker checks were stopped under Computer Use guidance. Requested unlock; do not claim those checks or a second physical PC passed.
- Existing GitHub repository is private. Keep visibility unchanged; the user authorized distribution, not exposure of all source/history. Publish the release there and offer the local ZIP for direct delivery to recipients without repository access.

## Publication results

- Pushed the release implementation and beginner README to origin/main; remote README content hash matches the local file.
- Published GitHub release v1.1.0 (not draft, not prerelease), marked Latest, targeting commit 094c7cbef8a027a1384751d51aba9cd714566a2a: https://github.com/djaxodnjs1234/university-timetable-system/releases/tag/v1.1.0 . Repository visibility remains private.
- Uploaded the complete ZIP and its SHA-256 file. GitHub's server-side asset digest matches the verified local ZIP.
- Downloaded both published assets through GitHub into a separate temporary directory. Downloaded ZIP is 162822150 bytes and its SHA-256 is 34e0a95cf942fa617384dd83af30ddd983e010631ce03fbcbcef323810736736, matching the original and published checksum file.
- Distribution/documentation scope is complete. The additional interactive checks stopped at the locked desktop; physical-PC acceptance and publisher signing remain open under plan 216 and were disclosed in release notes.
