# Relocate database into the app folder

1. Use the executed app's `data/timetable.db` as the only active database path.  
   Verify: the repository is configured from `AppContext.BaseDirectory/data`.
2. On first run after the path change, move the prior Documents database and SQLite sidecars into the app folder, replacing the stale in-app copy.  
   Verify: the Documents database file and its sidecars no longer remain after migration.
3. Build x64 WinUI and start the app once to perform the migration.  
   Verify: the app starts and the in-app database is present.
