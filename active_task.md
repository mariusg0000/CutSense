# Active Task

Status: in progress

## Request
Redesign the GUI: stages Design / Machining / Preview & Export, stage bar with customizable toolbox, Project and Properties panels, shared Preview & Export result, behavior fixes (revision split, eye vs machining inclusion). Approved 2026-10-08 ("go"). Design: `specs/design/ui-stages.md`; detail: `new_gui.md`; plan: `plan.md`.

## Approved scope and defaults
Toolbox customizable (user decision), horizontal in the stage bar; CAD lock extends to Preview & Export; Export disabled while preview out of date; deferred items listed in `ui-stages.md` Open Questions. User settings file transformed directly with backup (T2).

## Stage
T1 done (653 tests pass, committed). Subagents: none active.

## Next action
After compaction delete `need_compaction.md`, then start T2 (Shell layout) per `plan.md`.
