# CAM material removal simulator

WHAT: Simulates material removal from post-processed gcode on 2.5D stock heightmap, shows result in 3D OpenGL view with animated playback.
HOW: Current Preview & Export gcode text interpreted by NC interpreter with canned-cycle expansion ([backplot.md](backplot.md)); Core simulator cuts heightmap with tool shape; OpenGL control in Simulation view renders heightmap. Stock: [../document/document.md](../document/document.md); tools: [styles-libraries.md](styles-libraries.md); Preview & Export stage: [../ui/viewport.md](../ui/viewport.md).

## Scope

- 3-axis profile, pocket, drill, engrave, V-carve, 3D surface work on heightmap, one Z per cell.
- Excluded: undercuts, lathe, rotary, holder collision, comparison with model (gouge and rest material).
- Source is document preview gcode only; opened `.nc` file as direct source not delivered, see requirement below.

## Constraints

- Heightmap stores one top Z per cell, never below stock bottom; undercuts impossible by construction.
- BullNose tools simulated as flat end mill: tool data has no corner radius.
- Interpreter cycle expansion limits: dwell not modelled, G83 without Q acts as G81, incremental cycle mode not modelled.
- Leaving Simulation view or stage closes simulator. Core simulation has no UI or GL dependency.
- Step back and resolution change cost full recompute from start.

## Requirements

### [X] Gcode-driven simulation source
Simulator runs on current in-memory Preview & Export gcode text, never on separate produce run. Text interpreted with canned cycles expanded; each move carries source gcode line and active T word tool number.
Rationale: Gcode as source shows what machine will actually run — post, cycles, tool changes — not MOP toolpaths.
Sources: `src/CutSense.App/MainWindow.Simulator.cs` (`EnterSimulator`); `src/CutSense.Core/Cam/NcInterpreter.cs` (`NcInterpreter`); `src/CutSense.Core/Session/GcodePreview.cs` (`GcodePreview`)

### [X] Heightmap stock model and resolution
Stock built from Machining stock: offset, Surface as top Z, X/Y/Z sizes. Undefined stock: warning message, no simulation. Resolution about 1000 cells on long side by default, selectable 250, 500, 1000, 2000 cells.
Rationale: Heightmap is simple, fast and robust for 3-axis work, and renders as embossed silver block. Tradeoff: no undercuts, lathe or rotary.
Sources: `src/CutSense.Core/Cam/Simulation/StockHeightmap.cs` (`StockHeightmap`); `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`MaterialSimulator`); `src/CutSense.App/MainWindow.Simulator.cs` (`EnterSimulator`)

### [X] Tool shape cutting and tool resolution
Tool per T number resolved from MOP tools by number (MOP overrides included), else tool library by index, else first MOP tool as fallback. Moves whose tool has no data not cut; T numbers listed as missing in info line. Shapes: EndMill flat, BallNose spherical section, VCutter by included angle width matching depth, Drill 118 degree tip. Tool swept linearly along moves; arcs split at 0.01 mm chord tolerance; G81/G82/G83 cycles with G98/G99/G80 expanded to rapid/feed moves.
Sources: `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`MaterialSimulator`); `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`SimTool`); `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`ResolveTool`); `src/CutSense.Core/Cam/NcInterpreter.cs` (`NcInterpreter`)

### [X] Rapid-through-material flagging
Rapid G0 dipping below current material flagged: affected cells shown red, source gcode line reported in info.
Sources: `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`MaterialSimulator`); `src/CutSense.App/SimulatorView.cs` (`SimulatorView`)

### [ ] Simulating opened .nc file directly
Description: Opened `.nc` file can be chosen as simulation source directly, without producing document Preview & Export gcode first.
Acceptance: Opening `.nc` file and starting simulator shows material removal from that file with defined stock.

### [X] OpenGL 3D view and camera
OpenGL control used for simulator only: silver shaded top surface with side walls and bottom, tool drawn at its position, rapid-hit cells red, only changed cell rectangle re-uploaded. Orthographic quaternion orbit camera: free trackball orbit left drag, pan middle drag or Shift+drag, zoom to cursor wheel, Top/Front/Right/Left/Back/Bottom/Iso views with 0.3 s transition, Ctrl+drag rotation in 15 degree steps about one axis.
Rationale: Free rotation of about million-cell mesh needs GPU; CAD viewport stays CPU-drawn to limit complexity and avoid porting it. Tradeoff: second rendering path, unsafe buffer upload code. Decision applies to simulator only.
Sources: `src/CutSense.App/SimulatorView.cs` (`SimulatorView`); `src/CutSense.App/SimulatorCamera.cs` (`SimulatorCamera`); `src/CutSense.App/SimulatorCamera.cs` (`SimView`)

### [X] Simulation view and playback controls
Third view of Preview & Export, entered by `sim.open` Simulation command, Ctrl+K search, switches to output stage; leaving view or stage closes simulator. Controls: play/pause, speed, slider over gcode moves, step forward/back, resolution selector, axis view buttons, gcode list with current line highlighted, info line with current line, tool, XYZ, missing tools and rapid-through-material report. Warnings when stock undefined or no preview gcode.
Rationale: Step back recomputes from start instead of storing per-step history; cost grows with program length.
Sources: `src/CutSense.App/MainWindow.Simulator.cs` (`DefineSimulatorCommands`); `src/CutSense.App/MainWindow.Simulator.cs` (`EnterSimulator`); `src/CutSense.App/MainWindow.Simulator.cs` (`LeaveSimulator`); `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs` (`MaterialSimulator`)
