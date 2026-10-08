# Active Task

Status: in progress

## Request
Redesign the GUI: stages Design / Machining / Preview & Export, stage bar with customizable toolbox, Project and Properties panels, shared Preview & Export result, behavior fixes (revision split, eye vs machining inclusion). Approved 2026-10-08 ("go"). Design: `specs/design/ui-stages.md`; detail: `new_gui.md`; plan: `plan.md`.

## Approved scope and defaults
Toolbox customizable (user decision), horizontal in the stage bar; CAD lock extends to Preview & Export; Export disabled while preview out of date; deferred items listed in `ui-stages.md` Open Questions. User settings file transformed directly with backup (done in T2).

## Stage
T1, T2 done and committed (654 tests pass). Subagents: none active.

## Next action
After compaction delete `need_compaction.md`, then start T3 (Interaction) per `plan.md`. Include MOP Tool-row "Manage..." (opens Libraries window, `OpenLibraries()` in `MainWindow.Tools.cs`) and a MOP sample document for screenshots.
