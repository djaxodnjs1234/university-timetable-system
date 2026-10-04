# Fix false backup failure after file creation

1. Trace the backup flow after the project database file is written. Verify which later operation can raise a failure despite a valid file.
2. Keep save completion tied to the actual export result and prevent notification or file-update bookkeeping from relabeling a completed backup as failed. Verify restore behavior remains unchanged.
3. Run focused backup tests and build the Windows app, inspect the diff, then archive this plan.
