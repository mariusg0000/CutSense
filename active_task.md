# Active Task

Status: in progress

## Request
V-Carve flat clearing fixes (user: flat clearing ignores the tool diameter and clears wrongly): own depth increment for the flat tool (the MOP Depth Increment is for the V cutter only), levels computed from the material the V pass leaves (each island starts at its own height), Simple mode cuts the sloped walls with a V contour pass when a flat tool is set, viewport cut width of the follow-up path from the flat tool. Approved 2026-10-08 ("scrie plan.md si go"). Plan: `plan.md`; design: `specs/design/cam-parameters-presets.md` ("V-Carve flat clearing in depth levels", `[ ]`).

## Workflow stage
T1 delivered (core property FlatClearingDepthIncrement, levels in VCarveGenerator.ClearFlat, Simple outline pass, Shapes2D.IntersectRegions, tests). One transient Scenario9 determinism failure seen once mid-edit; not reproduced in 3 full runs. Findings: `ViewportControl.CutDiameter` uses the MOP (V) tool for the FollowUp moves; `VCarveGenerator.ClearFlat` clears one pass at the floor and Simple has no contour V pass. Test file for repro: scratchpad `t.camall` is disposable; `~/Untitled.camall` is the user's file (do not modify).

## Subagents
None.

## Blockers
None.

## Next action
T1, T2 done and committed (T2: `ViewportControl` draws FollowUp cut widths with the Flat Clearing Tool diameter via `FollowUpDiameter`; GUI check not run). Next: T3 per plan.md (specs). Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Each task close: tests pass, update plan/active_task, commit on main.
