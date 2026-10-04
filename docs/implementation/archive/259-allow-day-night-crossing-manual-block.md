# Allow manual blocks across the day/night boundary

1. Identify manual placement and validation paths for a two-hour block crossing periods 9 and 10. Verify that placement is permitted and only the relevant validation classification blocks persistence.
2. Classify the boundary-crossing block start as a warning when it accompanies an academic time-band deviation. Verify that unrelated block-start and other hard conflicts remain errors.
3. Update MAN-01 with the explicit user decision and add a regression test for manual save and finalization. Run the focused test suite and app build, then archive this plan.
