# Document Current SQLite Schema as DBML

1. Audit all schema creation and migration paths and compare them with the existing application database artifact.
   - Verify: every post-migration table, column, key, index, check, and relationship is accounted for.
2. Write a DBML ERD source for the effective production schema.
   - Verify: physical foreign keys are distinguished from application-level logical relationships.
3. Validate the DBML against the schema source and run the database regression tests.
   - Verify: table counts and schema-sensitive tests remain consistent.
