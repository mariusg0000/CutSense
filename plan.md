# Plan: V-Carve Simple: Target Depth as optional limit

Objective: in V-Carve Simple, Target Depth is an optional depth limit (thin material), its Inspector row shows in both modes; the Inspector shows long labels fully. Design: `specs/design/cam-parameters-presets.md` ("V-Carve Simple: Target Depth as optional limit", `[X]`). Approved 2026-10-08 ("go").

Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Project Status development. `malz_cad6.pdf` stays untracked.

## T1 Core: Simple limit  [X]
- `VCarveGenerator` plan: Simple with inlay None: limit = Surface - TargetDepth when > 0, else infinite; then the cutter reach limit as now. Warning when a flat floor remains and no Flat Clearing Tool (Simple).
- `PropertyRows`: Target Depth row visible in both modes; `MopHelp` text.
- Tests (`VCarveTests.cs`): Ø12 90deg 20x40, TD -3 -> max depth 3 and flat tool pass at Z -3; TD 0 -> depth 6; TD -8 -> 6; no flat tool + flat floor -> warning. Update tests that assumed otherwise.
- Verify: filtered `dotnet test`, full suite via test-runner.

## T2 App: Inspector labels  [X]
- `MopInspector.Line`: name wraps to a second line instead of ellipsis, same column width. Verify: build.

## T3 Specs  [X]
- `cam-operations-vcarve.md`, `cam-parameters-presets.md` (mark `[X]`), `cam-p1-operations.md`, `specs.md` if needed.

## Dependencies
T1 -> T2 -> T3.

## Process
Task close: tests pass, update plan.md and active_task.md, commit on main, compaction.
