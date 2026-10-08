# Room availability in advanced settings

1. Trace room persistence, cloning, validation, and solver constraints; define legacy rooms as available at every slot.
   - Verify: current room policies and all scheduling entry points are identified before editing.
2. Add a room time matrix under advanced settings and persist unavailable slots per project.
   - Verify: selecting a room reloads its saved states; older databases and project copies keep the intended states.
3. Enforce room availability in scheduling and report impossible fixed or room-only placements before generation.
   - Verify: unavailable room slots are excluded without changing unrelated room, professor, or course constraints.
4. Validate saved assignments and exercise edge cases, then update the confirmed policy.
   - Verify: targeted tests and the project test/build workflow pass, and migration preserves existing data.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --no-restore`: 283 passed before the final migration test was added.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore -m:1`: passed with 0 warnings and 0 errors.
- The five `RoomAvailabilityTests` methods passed when invoked directly from a temporary console harness, including restoration from an older project backup. The test runner could not reconnect to testhost during the final suite rerun, even with a 180-second connection timeout.
