# Active Task

Status: in progress, T0 next

## Task
Entity visibility (eye toggle on every CAD element, display-only) and entity groups (select, hide and machine a group as one unit; MOPs can reference groups).

## Class and plan
- Class: feature (data model, file format, UI structure), full Workflow.
- Plan: `plan.md` (decisions 1..10, tasks T0..T6). Approved 2026-10-08 ("go"; user away, best decisions taken autonomously, no interruption).
- Previous plans (workspace modes, sticky tools) are complete and in git history.

## Workflow stage
Plan written; compaction before T0.

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; close the app with Ctrl+Q.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, do T0 (design in specs) per plan.md; commit; then compaction before T1.
