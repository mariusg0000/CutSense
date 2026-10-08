# Active Task

Status: in progress

## Request
V-Carve fix: edges must stay straight on the outline. Simple mode (default): skeleton, no depth limit (only tool reach). Advanced mode: cutter around the outline at Target Depth; flat interior via Flat Areas to Geometry + Pocket with a flat end mill. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-operations-vcarve.md` (requirement "Simple and Advanced modes").

## Workflow stage
T1 (design) done. Next: T0, then T2.

## Subagents
None.

## Blockers
None.

## Next action
T0: commit src/CamAll.App/MainWindow.Simulator.cs (simulator tool fix). Then T2 per plan.md. Each task close: tests pass, update plan.md/active_task.md, commit, compact; specs at T5.
