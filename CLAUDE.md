# CLAUDE.md

All project rules live in AGENTS.md so that Claude Code, Codex and Antigravity share one source of truth.

@AGENTS.md

## Claude Code specifics

- Before starting a task, read `docs/ARCHITECTURE.md` and the task's section in `docs/PLAN.md`.
- Use plan mode for any task that touches `src/iMirror.App/Native/` or the window model (§9 of the architecture); show the plan before editing.
- When running tasks in parallel, use a separate git worktree per task.
