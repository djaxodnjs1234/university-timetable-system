# Diagnose cross-PC startup and publish 1.2.4

The owner requested an updated installer/release and reported that 1.2.3 would not start on another computer. Prioritize reliable startup over retaining older unused distribution assets. Preserve actual user databases/backups and keep main as the only branch.

1. Inspect the 1.2.3 installed payload, self-contained deployment settings, native prerequisites, launch sequence and existing diagnostics; gather the target-PC symptom/platform details.
   - Verify: identify concrete packaging/startup risks from evidence and distinguish them from unconfirmed target-PC causes.
2. Fix evidenced deployment/startup defects with the smallest change, and add meaningful regression checks where applicable.
   - Verify: required runtime/native components are included or installed, and diagnosable failures are surfaced without exposing private data.
3. Update the 1.2.4 release/install guidance, current constraints reference and contact PDF; generate the bundled example/manual through existing tools.
   - Verify: documents match the actual release/runtime and schema 19, and render/inspect every updated PDF page.
4. Run the full test suite, build the exact committed self-contained source, and package the installer with its checksum.
   - Verify: source revision/version/runtime match; required app, example, manual, constraints and license files are present.
5. Exercise installation, launch and upgrade on isolated data, and capture practical target-PC startup diagnostics where still needed.
   - Verify: installed app starts, schema-16 project data upgrades safely to 19, repeat setup/uninstall preserve data, and stated acceptance limits are accurate.
6. Publish 1.2.4 as latest with the installer/checksum/current PDF and verify anonymous public downloads. Record results and archive this plan.
   - Verify: main is clean and pushed, only main remains, remote artifacts match local files, and the reported cross-PC outcome is not overstated.

## Completion

- Release tests: 456 passed. Actual app startup, isolated 1.2.3-to-1.2.4 upgrade/repeat install/uninstall, schema-16-to-19 migration and local startup diagnostics passed.
- Published v1.2.4 from f716f73b746ee4850c701889949060aa2b4ef377. All three remote assets match local sizes/digests, including a full anonymous installer download.
- Current constraints PDF (4 pages) and manual (6 pages) were rendered and visually checked. Only main remains locally and remotely.
- See docs/reports/2026-12-31-release-1.2.4-verification.md for evidence and limitations. The owner's Windows 10 failure still requires target-PC retesting; no direct cause or resolution is claimed without those results.
