# Active Task

Status: in progress

## Request
V-Carve fix: edges must stay straight on the outline. Simple mode (default): skeleton, no depth limit (only tool reach). Advanced mode: cutter around the outline at Target Depth; flat interior via Flat Areas to Geometry + Pocket with a flat end mill. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-operations-vcarve.md` (requirement "Simple and Advanced modes").

## Workflow stage
T0, T1, T2 done. Next: T3 (Advanced mode).

## Subagents
None.

## Blockers
None.

## Next action
T3 per plan.md: Advanced path in VCarveGenerator.Prepare/Generate (Plan record has Limit/Region/Skeleton; Simple sets Limit=infinity then reach clamp), FlatAreas returns inset region in Advanced; tests. Existing limit tests were moved to cutter-reach (tool D 6). Each task close: tests pass, update plan/active_task, commit, compact; specs at T5.
