# Rewrite Final Project-Scoped Schema Plan

## Goal

Replace the earlier 41-table and intermediate project-input planning assumptions
with the agreed local single-editor target schema. The final target has 16
business tables because professor-specific allowed-room storage is removed.

## Steps

1. Write the agreed physical-schema contract and clone boundary.
   - Include the 16-table inventory, integrity rules, snapshot versioning,
     fixed-room semantics, and the complete saved-timetable clone contract.
   - Verify: every current solver input field and every saved-timetable result
     field has a named target location or is explicitly marked as retired.

2. Reconcile the target with the existing intermediate project schema.
   - Identify replacements for `ProjectCourses`, `ProjectCourseSections`,
     `ProjectCourseBlocks`, scheduling persistence, and legacy JSON tables.
   - Verify: no existing durable input is silently discarded; unsupported
     professor preference or room-availability data has an explicit product
     decision before implementation.

3. Define an implementation and migration order.
   - Require versioned SQLite migrations, enabled foreign keys, transactional
     project/timetable cloning, new-ID remapping, and legacy backup recovery.
   - Verify: the plan contains schema, migration, project-isolation, snapshot,
     manual-Cross, and clone round-trip tests.

4. Review the written plan for consistency with the agreed decisions, then
   archive this execution plan.
   - Verify: the delivered schema plan has no `ProfessorAllowedRooms` table,
     prevents conflicting room constraints, enforces one primary instructor,
     and defines a complete clone.
