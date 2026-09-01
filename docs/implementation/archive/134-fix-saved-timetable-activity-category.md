# Fix Saved Timetable Activity Category Constraint

## Goal

Allow every activity category emitted by the existing timetable creation and
editing paths while keeping the database constraint explicit.

## Completed steps

1. Traced every saved-timetable activity category written by the application.
   - Found that `시간표 저장` and four other application values were absent
     from the version 11 database check.
2. Added version 12 migration that backs up and rebuilds only the activity table
   with all existing application category values.
   - Existing version 11 databases upgrade automatically without changing the
     immutable version 11 migration checksum.
3. Added regression coverage for upgrading the old constraint and persisting all
   application categories.
   - Verified with 116 passing data tests and a warning-free application build.
