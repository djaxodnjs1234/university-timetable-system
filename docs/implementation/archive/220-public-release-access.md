# Public Repository and Release Access

The user explicitly requested switching the existing repository to public on 2026-12-09.

1. Change the existing GitHub repository visibility to public.
   - Verify: GitHub reports PUBLIC and unauthenticated requests can read the repository and release.
2. Remove obsolete private-access wording from the README, startup guide and published release notes. Refresh packaged guides and ZIP checksum without changing application binaries.
   - Verify: updated ZIP files match the previously verified release except the intended guide updates; its checksum matches the release asset.
3. Push documentation, upload the refreshed release assets, and verify anonymous release downloads.
   - Verify: public repository/release/download endpoints respond successfully and uploaded asset digests match local files. Archive this plan.

## Results

- Repository visibility changed to PUBLIC with the user's explicit authorization. Unauthenticated repository and latest-release API requests return HTTP 200.
- README, plain-text startup guide and release notes now state that downloads are public. Pushed these documentation changes to origin/main; the raw README is accessible without authentication and contains the new guidance.
- Refreshed the ZIP and its checksum. Compared every file against the previously verified ZIP: only `먼저 읽어주세요.txt` changed; the other 645 files, including all application binaries, example database and PDF, are byte-identical.
- Public ZIP: 162822153 bytes, SHA-256 54dc7b3708d020a6802a896eaf88b87fe407acb4fcb5235eda6eb7b1399fdf1b. Uploaded asset digests match both local files.
- Without any authorization headers, requested byte ranges from the ZIP and checksum download links. Both returned HTTP 206; the ZIP starts with its valid PK header and the downloaded checksum matches the local ZIP hash.
- Published v1.1.0 remains a normal, non-draft release. Completed configuration, documentation, archive-content and anonymous-download checks; application code was unchanged.
