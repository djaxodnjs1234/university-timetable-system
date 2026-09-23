# Normalize Project Database

## Goal

Make the normalized project course, timetable version, and assignment tables the
only live relational storage while preserving the existing application behavior.

## Completed steps

1. Added a transactional version 11 migration that replaces the legacy schema,
   records a generated checksum, enables foreign-key enforcement and WAL, and
   validates foreign keys and database integrity after conversion.
   - Verified by upgrading a populated version 10 database without data loss.
2. Moved project input persistence to `ProjectCourses`, sections, blocks, and
   normalized professor, room, fixed-slot, Cross, and preference tables.
   - Verified by input round-trip and project-isolation tests.
3. Made timetable versions and version assignments authoritative, normalized
   manual Cross links, and finalized immutable timetable versions.
   - Verified by promotion, edit, clone, finalization, deletion, and reload tests.
4. Added checks, unique constraints, project-scoped foreign keys, timestamps,
   snapshot schema routing, migration metadata verification, and query indexes.
   - Verified by 115 passing data tests and a warning-free application build.
