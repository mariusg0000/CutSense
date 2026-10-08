# Plan: Material removal simulator

## Objective

Simulate material removal from post-processed gcode on a 2.5D heightmap stock, rendered with
OpenGL in a dedicated Simulate tab, with free and axis-snapped camera rotation and animated playback.

## Agreed decisions

- Source: post-processed gcode of the document (generated in memory) or an opened .nc file.
- Model: 2.5D heightmap (Z per cell); no undercuts. Lathe and rotary are out of scope.
- Stock: Machining `Stock` (OffsetX/Y, Surface = top Z, SizeX/Y/Z). Undefined stock: clear message, no simulation.
- Resolution: automatic ~1000 cells on the long side; manual override in the Simulate tab.
- Tool: by T word, looked up by `Tool.Index` in the tool library; fallback to the MOP tool; otherwise ask for diameter.
- Tool shapes: EndMill, BallNose, VCutter (angle), BullNose (corner radius if available, else EndMill), Drill (118 degree tip).
- Arcs G2/G3 split into segments with 0.01 mm chord tolerance.
- Rapid (G0) through material: flagged red (region and gcode line). No holder collision, no model comparison (gouge/rest) in this version.
- Rendering: OpenGL (`OpenGlControlBase`, Avalonia 12) for the simulator only; the CAD viewport stays CPU-drawn.
- Camera: free trackball orbit (left drag), pan (middle drag or Shift+drag), zoom to cursor (wheel), views Top/Front/Right/Left/Back/Bottom/Iso with a short animated transition, Ctrl+drag rotates in 15 degree steps around one axis chosen from the drag direction.
- Playback: play/pause, speed, slider over gcode lines, step forward/back; current gcode line highlighted. Step back recomputes from the start to the target line.

## Tasks

### T1 Core: interpreter for simulation  [X]
- Extend `src/CamAll.Core/Cam/NcInterpreter.cs`: per-move source line number and active tool number (T word, M6 accepted); canned cycles G81/G82/G83 with G98/G99 and G80 expanded into rapid/feed moves.
- Existing NC File MOP and back-plot behavior unchanged (existing `NcFileTests` pass).
- Tests: T and line numbers on moves; G81 at R/Z gives rapid to R, feed to Z, retract per G98/G99; G83 pecks; G80 cancels; unknown words still warn once.

### T2 Core: heightmap and material simulator  [X]
- New `src/CamAll.Core/Cam/Simulation/StockHeightmap.cs` (grid, cell size, Z array, from Stock and resolution).
- New `src/CamAll.Core/Cam/Simulation/MaterialSimulator.cs`: tool shape profiles, linear sweep cut, arc segmentation, rapid-in-material detection, `AdvanceTo(moveIndex)`, `Reset()`, dirty rectangle per step, tool resolution (T -> library -> MOP -> missing).
- Tests: end mill slot width and depth; ball nose circular cross-section; V-cutter width at given depth; drill hole; G0 through stock flagged with its line; undefined stock error; AdvanceTo after Reset equals a straight run.

### T3 App: OpenGL simulator viewport  [X]
- New `src/CamAll.App/SimulatorView.cs` (`OpenGlControlBase`): mesh from heightmap (top surface plus side walls), normals, silver shading shaders, partial buffer upload from the dirty rectangle, tool drawn at the current position, red overlay for rapid-in-material cells.
- Camera: trackball orbit, pan, zoom to cursor, axis views with transition, Ctrl 15 degree snap.
- Verify: build; run the app; screenshot of a simulated part from several views.

### T4 App: Simulate tab and playback  [X]
- Simulate tab/workspace next to the existing tabs; command in the menu and Ctrl+K search.
- Playback bar (play/pause, speed, slider, step forward/back), gcode list with current line highlight, tool info, resolution setting, messages (undefined stock, missing tool).
- Verify: run with a test document containing profile, pocket, drill and v-carve MOPs; check playback, step back, axis views; screenshot.

### T5 Specs  [ ]
- `specs/design/cam-simulator.md` (recorded after the go, before T1).
- `specs/implemented/cam-simulator.md`; decision record (OpenGL for simulator only, 2.5D heightmap); update `specs/specs.md` and `specs/project-context.md`.

## Dependencies

T1 -> T2 -> T3 -> T4 -> T5. Design spec written before T1.

## Verification

- Core tests via `dotnet test` (test-runner for the full suite); all pass.
- App: build and manual run with screenshots (T3, T4).

## Process

- Working context: `plan.md`, `active_task.md`; commit on main after each task; context compaction between tasks.

## Notes
- T1: cycles are opt-in via `expandCycles` because `NcFileTests.FirstUnknownLineIsReportedOnce` expects G81 to warn in the NC File MOP.
- T2: BullNose is simulated as a flat end mill (tool data has no corner radius).
- T3: SimulatorCamera is orthographic; SimulatorView takes a MaterialSimulator (`Simulator`), `Refresh()` after AdvanceTo, `GoTo(SimView)`. Verified with a scratch harness (iso/front/top views, rotate, step forward/back, red rapid, tool). Needs a transparent Render fill to receive pointer events.
- T4: `MainWindow.Simulator.cs`: Sim tab toggle / `sim.open` command (Ctrl+D 4); gcode produced in memory, interpreted with expandCycles; playback timer, slider, step, speed, resolution, view buttons, gcode list. Verified on a profile+pocket+drill+vcarve document (play, step back/forward, Top view, rapid-through-material red). Full suite 635 pass.
