# AGENTS.md

Codex-compatible project instructions. These preserve the useful guidance from
`CLAUDE.md` without relying on Claude-specific commands, slash commands,
agents, or tool assumptions.

Behavioral guidelines to reduce common LLM coding mistakes. Merge with project-specific instructions as needed.

**Tradeoff:** These guidelines bias toward caution over speed. For trivial tasks, use judgment.

## 1. Think Before Coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

Before implementing:
- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them - don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

## 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

## 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:
- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it - don't delete it.

When your changes create orphans:
- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.

The test: Every changed line should trace directly to the user's request.

## 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:
- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multi-step tasks, state a brief plan:
```
1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]
```

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.

## 5. Plan File & Test Workflow

**Every non-trivial task: write a plan file first, test after implementing, then archive.**

1. **Create the plan file** — Before starting, create a plan file (`.md`) in
   `docs/implementation/`. Include steps and a verify check for each step.
   - **Write the plan file in English** — it is read by AI, so keep it clear and concise
     in English regardless of the conversation language.
   - **Number the plan file** — prefix the filename with a zero-padded sequence number
     based on the existing files in `docs/implementation/` and `docs/implementation/archive/`
     (e.g. `06-edit-existing-timetable.md`).
2. **Implement** — Follow the plan.
3. **Test** — When implementation is done, always run tests (the project's test suite,
   or run the real app to confirm behavior). Never report a task complete without testing.
4. **Archive** — When the task is fully done, move the plan file to
   `docs/implementation/archive/`.

Trivial tasks (typo fixes, etc.) are left to judgment.

## 6. Explain Hard Concepts

**When a reply uses a technical concept the user may not know, add a glossary at the bottom.**

The user has told us that terms like "DI singleton", "session mode", "CRUD",
"binding-target instance", and "snapshot data" are hard to follow.

- When a user-facing reply leans on a non-trivial technical term, append a short
  **용어 정리 / Glossary** section at the end of that reply.
- Define each term in one or two plain sentences, tied to this project where possible.
- Only include terms actually used in that reply; do not pad. Skip the glossary entirely
  for replies that use no such terms.
- The conversation language is Korean — write the glossary in Korean.

## 7. Project map

Layout, build/test commands, data safety and release steps are in `docs/architecture.md`,
`docs/development.md`, `docs/data.md` and `docs/release.md` (entry point: `CLAUDE.md`).
Never delete `%LOCALAPPDATA%\TimetableScheduler`, `data\*.db` files or backups while cleaning up.

---

**These guidelines are working if:** fewer unnecessary changes in diffs, fewer rewrites due to overcomplication, and clarifying questions come before implementation rather than after mistakes.

---
