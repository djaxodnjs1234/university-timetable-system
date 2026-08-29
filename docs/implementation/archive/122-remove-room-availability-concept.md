# Remove Room Availability Concept

1. Audit every production and test reference to time-based room availability.
   - Verify: unrelated room constraints such as capacity, overlap, fixed room, and prohibited room remain in scope.
2. Remove room-availability UI, models, service/repository APIs, schema, migration, validation, solver input, and rule-catalog entries.
   - Verify: no production execution path reads, writes, validates, or displays room availability.
3. Update only tests and fixtures that exercised the removed concept.
   - Verify: remaining tests still cover professor time states and all unrelated room constraints.
4. Run the complete test suite and WinUI build, then search for residual runtime references.
   - Verify: tests pass, source compiles, and any retained mention is historical documentation or the one-time schema removal migration only.

