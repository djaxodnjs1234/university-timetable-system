# Manual Cross Guidance and Room Save

1. Confirm the current Cross eligibility and room detail save paths. Verify the help text describes only rules enforced by registration.
2. Reject Cross pairs whose sections share a professor or fixed room, and show the Cross requirements beside the selector. Verify invalid pairs cannot be registered and the guidance covers the section, professor, and fixed-room conditions.
3. Make the room type toggle update only the pending detail form until Basic Info Save is clicked. Verify selecting another room discards the pending type and saving persists it with capacity.
4. Run focused tests and build the WinUI app. Verify the changes compile and existing behavior remains intact.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --no-restore`: 280 passed.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj --no-restore`: 0 warnings, 0 errors.
- `git diff --check`: passed.
