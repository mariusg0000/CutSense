# Active Task

Status: in progress

## Request
Redesign the GUI: stages Design / Machining / Preview & Export, stage bar with customizable toolbox, Project and Properties panels, shared Preview & Export result, behavior fixes (revision split, eye vs machining inclusion). Approved 2026-10-08 ("go"). Design: `specs/design/ui-stages.md`; detail: `new_gui.md`; plan: `plan.md`.

## Approved scope and defaults
Toolbox customizable (user decision), horizontal in the stage bar; CAD lock extends to Preview & Export; Export disabled while preview out of date; deferred items listed in `ui-stages.md` Open Questions. User settings file transformed directly with backup (done in T2).

## Stage
T1-T4 done and committed (T4: 579e94f); T5 done and committed; T6 next. Subagents: none active.

## Next action
Start T6 (specifications) per `plan.md` after compaction. Sample doc with 2 MOPs: scratchpad `two.cts` (no stock defined, so Simulation shows a warning).
