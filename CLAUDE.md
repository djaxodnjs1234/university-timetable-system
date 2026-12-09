# CLAUDE.md

Project rules live in `AGENTS.md` (read it first: plan file workflow, surgical changes, test before reporting done,
Korean glossary in user-facing replies). Pointers:

- `docs/architecture.md` — projects, dependency rules (enforced by `ArchitectureTests`), runtime flow
- `docs/development.md` — build/test/inspect commands, safe running (`TIMETABLE_DATA_DIRECTORY`)
- `docs/data.md` — DB location, schema version, project transfer, first-run example/tutorial markers
- `docs/release.md` — `scripts/publish-release.ps1`, Inno Setup, acceptance checks
- `docs/example-sources.md` — bundled example sources and regeneration
- `docs/implementation/` — numbered plans (`archive/` for finished ones)

Never delete user data (`%LOCALAPPDATA%\TimetableScheduler`, any `data\*.db`, backups) while cleaning.
