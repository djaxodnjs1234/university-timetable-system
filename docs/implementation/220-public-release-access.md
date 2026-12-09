# Public Repository and Release Access

The user explicitly requested switching the existing repository to public on 2026-12-09.

1. Change the existing GitHub repository visibility to public.
   - Verify: GitHub reports PUBLIC and unauthenticated requests can read the repository and release.
2. Remove obsolete private-access wording from the README, startup guide and published release notes. Refresh packaged guides and ZIP checksum without changing application binaries.
   - Verify: updated ZIP files match the previously verified release except the intended guide updates; its checksum matches the release asset.
3. Push documentation, upload the refreshed release assets, and verify anonymous release downloads.
   - Verify: public repository/release/download endpoints respond successfully and uploaded asset digests match local files. Archive this plan.
