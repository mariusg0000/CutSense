# CAM material removal simulator

WHAT: Simulates material removal from post-processed gcode on a 2.5D stock and shows the result in a 3D view with animated playback.
HOW: Gcode (the document's generated output or an opened .nc file) is interpreted by the NC interpreter ([cam-ncfile-backplot.md](cam-ncfile-backplot.md)) into moves with line numbers and tool numbers; a Core simulator cuts a heightmap with the tool shape; an OpenGL control in the Simulate tab renders the heightmap. Stock: [document-model.md](document-model.md); tools: [cam-styles-libraries.md](cam-styles-libraries.md).

## Scope

Heightmap (one Z per cell) simulation for 3-axis work: profile, pocket, drill, engrave, V-carve, 3D surface. Excluded: undercuts, lathe, rotary, holder collision, comparison with the model (gouge and rest material).

Approval (document scope): approved 2026-10-08 (user: "go, executa tot planul").

## Requirements

### [X] Simulation model

**Description:**
- Stock from the Machining Stock block (offset, top Z = Surface, sizes). Undefined stock: message, no simulation.
- Automatic resolution of about 1000 cells on the long side, manual override.
- Tool from the T word, looked up by index in the tool library; fallback to the MOP tool; otherwise the diameter is requested. Shapes: EndMill, BullNose, BallNose, VCutter, Drill.
- Arcs split into segments with 0.01 mm chord tolerance. Canned cycles G81/G82/G83 with G98/G99/G80 are expanded.
- Rapid moves through material are flagged red, with their gcode line.

**Acceptance:** end mill slot has the tool width and commanded depth; ball nose leaves a circular section; V cutter width matches depth and angle; a G0 through stock is flagged; undefined stock reports an error.

**Implemented:** [cam-simulator.md](../implemented/cam-simulator.md)

**Rationale:** a heightmap is simple, fast and robust for 3-axis work, and renders as the embossed silver block users expect.

### [X] 3D view and camera

**Description:** OpenGL control (Avalonia `OpenGlControlBase`) used for the simulator only; silver shaded stock with side walls, tool drawn at its position, only the changed area re-uploaded. Camera: free trackball orbit (left drag), pan (middle drag or Shift+drag), zoom to cursor (wheel), Top/Front/Right/Left/Back/Bottom/Iso views with a short transition, Ctrl+drag rotation in 15 degree steps around one axis.

**Acceptance:** free and axis-snapped rotation work; views switch correctly; rotation stays fluent at the default resolution.

**Implemented:** [cam-simulator.md](../implemented/cam-simulator.md)

**Rationale:** free rotation of a million-cell mesh needs the GPU; the CAD viewport stays CPU-drawn to limit complexity.

### [X] Simulate tab and playback

**Description:** Simulate tab with play/pause, speed, slider over gcode lines, step forward/back, gcode list with the current line highlighted, tool info, resolution setting, messages. Step back recomputes from the start. Command in the menu and Ctrl+K search.

**Acceptance:** playback of a document with profile, pocket, drill and V-carve MOPs shows progressive removal; stepping back restores the earlier state.

**Implemented:** [cam-simulator.md](../implemented/cam-simulator.md)

## Open Questions

None.
