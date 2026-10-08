# Plan: V-Carve simple and advanced modes

## Objective

Make V-carved letters keep straight edges exactly on the drawn outline. Simple mode (default) follows the medial axis with no depth limit. Advanced mode cuts only around the outline at a set depth; the inside is cleared flat by a separate flat end mill.

## Agreed decisions

- New MOP property `VCarveMode { Simple, Advanced }`, default Simple.
- Simple: tip depth = R / tan(A/2) everywhere, with no Target Depth clamp. The cone always touches both edges, so the edges stay straight.
  - Where the tool diameter cannot reach R (R > D/2), the path is still clamped at D/2 / tan(A/2). A warning names the overflow; there is no silent flat cut.
  - Depth Increment passes stay (they cap intermediate passes only; the final pass is unclamped).
- Advanced: the V cutter runs around the outline at Target Depth.
  - Its path is the outline inset by Target Depth * tan(A/2), so the top edge of the cut falls exactly on the outline.
  - Where a stroke is narrower than 2 * that inset, the medial-axis (simple) depth is used, so thin parts stay correct.
  - Corners: the tip follows the medial axis branch from the inset corner to the outline corner (rising to 0), so corners stay sharp.
  - The flat inside (the region inset by Target Depth * tan(A/2)) is cleared by a separate flat end mill, through the existing "Flat Areas to Geometry" + Pocket flow. No extra clearing inside the V-carve MOP.
- Flat Bottom Clearing "SameTool" keeps its current behavior in Simple only when a Target Depth limit applies; Advanced ignores it.
- Inlay modes (Female/Male) keep their current behavior; out of scope.
- Project Status development: no file-format migration; the new property defaults to Simple when absent (normal property default).

## Tasks

### T0 Commit simulator tool fix  [X]
- Commit `src/CamAll.App/MainWindow.Simulator.cs` (T numbers resolve to the emitting MOP's tool).

### T1 Design spec  [X]
- Update `specs/design/cam-operations-vcarve.md`: Simple / Advanced requirements with progress `[ ]`, acceptance and rationale (straight edges; depth via Advanced).

### T2 Core: Simple mode without depth limit  [X]
- `src/CamAll.Core/Cam/Options.cs`: `enum VCarveMode { Simple, Advanced }`.
- MOP property `VCarveMode` (property table, default Simple, inspector visible for V-Carve).
- `VCarveGenerator.Prepare`: in Simple, limit = tool reach D/2 / tan(A/2) only (Target Depth ignored); warning when the max skeleton R exceeds D/2.
- Tests (`VCarveTests.cs`): a 12 mm wide rectangle with a 90 degree V gives depth 6 at the centre and 0 at the edges, with no flat; with Target Depth 2 set, Simple still reaches 6; a too-small tool gives the warning.

### T3 Core: Advanced mode  [X]
- `VCarveGenerator`: Advanced path = inset ring of the region by d * tan(A/2) at Z = surface - d, plus skeleton segments where R < inset radius (simple depth) and corner branches up to the outline.
- `FlatAreas` returns the inset region in Advanced, for "Flat Areas to Geometry" -> pocket with a flat end mill.
- Tests: wide rectangle, depth 3, 90 degrees: the ring is inset 3 at Z -3; the flat area equals the inset rectangle; a narrow stroke (< 6 wide) gets the simple depth; a square corner reaches the outline corner at Z 0.

### T4 Verify in app  [ ]
- Build; the "A" document (`~/Untitled.camall`) in Simple and in Advanced (+ pocket MOP with a flat end mill from flat areas), shown in the simulator; straight edges on the outline; screenshots.
- Full suite via test-runner.

### T5 Specs  [ ]
- `specs/implemented/cam-p1-operations.md` (V-Carve section), design marks `[X]`, `specs/specs.md` keywords/descriptions, decision record (Simple without depth limit; Advanced outline + separate flat tool).

## Dependencies

T0 independent. T1 -> T2 -> T3 -> T4 -> T5.

## Verification

- Core tests via `dotnet test` (filtered); full suite via test-runner; all pass.
- App: simulator screenshots of Simple and Advanced on the "A".

## Process

- Working context: `plan.md`, `active_task.md`; commit on main after each task; compaction between tasks.
