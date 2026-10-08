# Active Task

Status: in progress

## Request
V-Carve fix: edges must stay straight on the outline. Simple mode (default): skeleton, no depth limit (only tool reach). Advanced mode: cutter around the outline at Target Depth; flat interior via Flat Areas to Geometry + Pocket with a flat end mill. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-operations-vcarve.md` (requirement "Simple and Advanced modes").

## Workflow stage
T0-T4 done (A verified via CLI post: Simple reaches tool reach 6 with warning; Advanced depth 3 and 6 emit exact Z; full suite passes; Scenario9 flat-bottom test updated to tool-reach limit). Next: T5 specs.

## Subagents
None.

## Blockers
None.

## Next action
T5 per plan.md. Advanced implemented in VCarveGenerator (CarveOutline ring per cap, saturated skeleton segments dropped, clearFlats off). Each task close: tests pass, update plan/active_task, commit, compact; specs at T5.
Also update the file header comment of VCarveGenerator (mentions only simple) at T5.
