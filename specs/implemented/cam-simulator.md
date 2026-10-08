# CAM material removal simulator

WHAT: Simulation view of Preview & Export that cuts a 2.5D heightmap of the stock with the document's post-processed gcode and shows it in an OpenGL 3D view with animated playback.
HOW: The gcode is the shared Preview & Export text ([ui-shell.md](ui-shell.md)), interpreted by `NcInterpreter` (cycles expanded), cut by a Core `MaterialSimulator`, and rendered by `SimulatorView` (`OpenGlControlBase`). Design: [cam-simulator.md](../design/cam-simulator.md).

## Scope

Delivered: heightmap simulation for 3-axis work, OpenGL view with camera, playback. Not delivered: undercuts, lathe, rotary, holder collision, comparison with the model, simulating an opened .nc file (document output only).

## Behavior and Contracts

- **Interpreter:** each `Move` carries its source line and the active tool (T word, M6 accepted). `Parse(..., expandCycles: true)` expands G81/G82/G83 with G98/G99/G80; the default parse (NC File MOP) is unchanged and still warns on cycles.
- **Heightmap:** `StockHeightmap` is built from the Machining Stock (offset, Surface = top Z, sizes) at about 1000 cells on the long side or a chosen resolution. Undefined stock gives a message and no simulation.
- **Cutting:** `MaterialSimulator` sweeps the tool linearly; arcs are split with 0.01 mm chord tolerance. `AdvanceTo(moveIndex)` moves forward; going back resets and recomputes from the start. `TakeDirty()` returns the changed cell rectangle for partial upload.
- **Tools:** resolved by T number from the tool library, else the first MOP's tool; tools with no data are listed as missing. EndMill, BallNose, VCutter (angle), Drill (118 degree tip); BullNose is simulated as a flat end mill (tool data has no corner radius).
- **Rapids:** a G0 that dips below the material is flagged; the cells show red and the gcode line is reported.
- **View:** silver shaded top surface plus side walls, tool drawn at its position. Orthographic quaternion orbit camera: free rotation (left drag), pan (middle or Shift+drag), zoom to cursor (wheel), Top/Front/Right/Left/Back/Bottom/Iso with a 0.3 s transition, Ctrl+drag rotates in 15 degree steps about one axis.
- **View:** the third view of Preview & Export (command `sim.open` "Simulation", Ctrl+K search; it switches to the stage). The simulator runs on the current preview text, never on a separate produce. Playback bar: play/pause, speed, slider over gcode lines, step forward/back, resolution, view buttons; gcode list with the current line highlighted; info line (line, tool, XYZ, missing tools, rapid through material). Without a defined stock a warning is shown.

## Integration and Constraints

- The CAD viewport stays CPU-drawn; OpenGL is used only here ([decision](../decisions/2026-10-08-2500-cam-simulator-opengl-view-2-5d-heightmap-gcode-driven-silver-shading.md)).
- Leaving the Simulation view or the stage closes the simulator; Core has no UI or GL dependency.
- Step back and resolution changes cost a full recompute.

## References

- `src/CutSense.Core/Cam/NcInterpreter.cs`, `src/CutSense.Core/Cam/Simulation/StockHeightmap.cs`, `src/CutSense.Core/Cam/Simulation/MaterialSimulator.cs`
- `src/CutSense.App/SimulatorCamera.cs`, `src/CutSense.App/SimulatorView.cs`, `src/CutSense.App/MainWindow.Simulator.cs`
- `tests/CutSense.Tests/MaterialSimulatorTests.cs`, `SimulatorCameraTests.cs`, `NcFileTests.cs`
- Related: [cam-ncfile-backplot.md](cam-ncfile-backplot.md)
