# CAM NC File operation and back plotting

WHAT: Defines the NC File MOP that includes an external gcode file in the output and displays its toolpaths, and the conversion of those toolpaths to drawing geometry.
HOW: The gcode file is parsed with a basic interpreter (G0, G1, G2, G3 and the modal state needed to place them) into toolpath moves for display. The file's text is included verbatim in the gcode output of the drawing. Common MOP model: [cam-operations-common.md](cam-operations-common.md); output pipeline: [gcode-output.md](gcode-output.md).

## Scope

All P3. Subroutines and complex gcode syntax (macros, canned cycles other than basic moves, variables) are not interpreted; such lines are passed through but not drawn, and the MOP reports the first unrecognised line in the message window.

Approval (document scope): specification approved 2026-10-07; implementation approved 2026-10-08 (user: continue the plan until the application is complete).

## Requirements

### [~] Opening gcode files

**Description:** (P3) Gcode files are opened with File - Open or dragged onto the drawing view. The file becomes an NC File MOP in the tree; extensions recognised include `.nc`, `.ngc`, `.txt`, `.tap`, `.gcode`. Toolpaths are shown after generation. Double clicking the MOP opens the source file in the configured gcode editor ([gcode-output.md](gcode-output.md)).

**Implemented:** [cam-ncfile-backplot.md](../implemented/cam-ncfile-backplot.md); drag-drop and double-click are not built.

**Acceptance:** opening a simple gcode file with line and arc moves shows its toolpath in the view.

### [~] NC File MOP properties

**Description:** (P3)
- **Source File:** the gcode file to read, back plot and include in the output.
- **Arc Center Mode:** Absolute or Relative; how I and J of arc moves (G2, G3) are interpreted.
- **Distance Mode:** Absolute or Relative; how X, Y, Z are interpreted.
- Shared: Name, Enabled, Style, Tag, Start Point, Tool Number, Tool Diameter, Tool Profile, Work Plane, Cut Feedrate, Plunge Feedrate, Max Crossover Distance, Optimisation Mode, Custom MOP Header, Custom MOP Footer.
After changing options the toolpaths must be regenerated. The MOP is not based on drawing objects.

**Implemented:** [cam-ncfile-backplot.md](../implemented/cam-ncfile-backplot.md); the common properties that do not apply to a file are not offered.

**Acceptance:** a file using relative arc centres displays correct arcs only with Arc Center Mode Relative.

### [X] Inclusion in output

**Description:** (P3) The contents of the referenced file are written into the drawing's gcode output at the MOP's position, between its Custom MOP Header and Footer, with the Part's order. The file is read at generation time, so later edits are included without re-opening. A missing file produces an error message and no output for the MOP.

**Implemented:** [cam-ncfile-backplot.md](../implemented/cam-ncfile-backplot.md).

**Acceptance:** editing the source file and producing gcode again includes the change.

### [X] Toolpath to geometry

**Description:** (P3) The context command **Toolpath To Geometry** converts the displayed moves of an NC File MOP (and, per [cam-operations-common.md](cam-operations-common.md), of other MOPs) into polylines in the active layer: feed moves and arcs become polylines with bulges; rapids are not converted. The result can be edited, used as MOP sources, or exported to DXF ([io-formats.md](io-formats.md)).

**Implemented:** [cam-ncfile-backplot.md](../implemented/cam-ncfile-backplot.md).

**Acceptance:** a gcode file with one square pass converts to one closed polyline; the arc moves have bulge values.

## Open Questions

- Supported gcode dialect (LinuxCNC, Mach3, generic) subset is fixed: G0-G3 with centre or R arcs, G90/G91, G90.1/G91.1; see the Implemented document.
