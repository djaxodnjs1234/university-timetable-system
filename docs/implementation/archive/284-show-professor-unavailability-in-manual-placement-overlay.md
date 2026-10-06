# Show professor unavailability in manual placement overlay

1. Inspect the existing manual placement warning path and the save validator's professor availability rule. Verify that the overlay uses the same professor and time data.
2. Add professor unavailability to placement warnings for selected and staged blocks, including every period in a block. Verify warning color and reason through focused tests.
3. Run the relevant test suite and app build. Verify both pass, check the diff, then archive this plan.

## Outcome

- Selected and staged placement overlays now warn for primary and coteaching professors' unavailable slots across the full block.
- The data test suite passed (259 tests), and the app build passed with no errors or warnings.
- The canonical policy edit was rejected by automatic approval review because the user requested an overlay behavior change without explicitly authorizing a policy document change. The policy file was left untouched.
