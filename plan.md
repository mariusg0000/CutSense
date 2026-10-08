# Plan: V-Carve flat clearing in depth levels

Objective: the flat clearing of a V-Carve MOP cuts in depth levels with its own increment, each island starting at its own height, the V pass cuts the sloped walls in Simple too, and the viewport shows the flat tool's width. Design: `specs/design/cam-parameters-presets.md` ("V-Carve flat clearing in depth levels"). Approved 2026-10-08 ("scrie plan.md si go").

Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Project Status development.

## T1 Core: property and levels  [X] (suite 650 passing)
- `MopSchema`: `FlatClearingDepthIncrement` (V, default 0); `MopHelp` text; `PropertyRows`: Section "V-Carve", unit mm, visible only with Flat Clearing Tool.
- `VCarveGenerator`: Simple with a flat tool and a flat region also runs `CarveOutline` at cap = limit (before the clearing). `ClearFlat` loops levels c = k * increment (then limit); remaining = `Shapes2D.Offset(region, -(2*limit - c) * t)`, skip when empty; centres = `Offset(region, -(c*t + r))` intersected with `Offset(remaining, +r)`; rings via `RegionFill` at Z = surface - c; one `PathWriter`, retract at the end.
- Tests (`VCarveTests.cs`, from the design acceptance): levels Z -1/-2/-3; level -1 inside the region inset by 5; centres in x 4.5..15.5; increment 0 gives one pass; narrow island skipped at upper levels; V Depth Increment does not change clearing; no flat tool unchanged. Update existing tests that assumed a single pass.
- Verify: filtered `dotnet test`, then full suite via test-runner.

## T2 App: cut width  [X] (build ok, suite 650 passing; GUI check not run)
- `ViewportControl`: cut width of the `FollowUp` moves uses the Flat Clearing Tool diameter (separate width batch).
- Check in the app (screenshots): Untitled.camall copy with Flat Clearing Tool 3 mm: levels, widths, inspector row visibility. Window origin: use absolute coordinates (see previous runs).

## T3 Specs  [X]
- `cam-p1-operations.md`, `cam-operations-vcarve.md`, `cam-parameters-presets.md` (mark `[X]`), `specs.md` if needed, decision record only if a significant choice emerges.

## Dependencies
T1 -> T2 -> T3.

## Process
Task close: tests pass, update plan.md and active_task.md, commit on main, compaction.
