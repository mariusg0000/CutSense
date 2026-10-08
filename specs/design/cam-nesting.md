# CAM nesting

WHAT: Defines nesting: repeating all MOPs of a Part at several positions on the machine table, with grid, iso-grid, manual and point-list placement, a gcode output order setting, and use with a rotary axis.
HOW: Nesting is a composite property of the Part ([cam-operations-common.md](cam-operations-common.md)). Toolpaths are generated once for the original and replicated at each nest position; the gcode contains every copy in full (no subroutines), which enlarges the file but avoids controller subroutine issues.

## Scope

All P3. Nesting applies to the whole Part, never to individual MOPs. It is a placement feature, not an auto-packing algorithm.

Approval (document scope): specification approved 2026-10-07; implemented 2026-10-08 with gaps listed in [the Implemented document](../implemented/cam-nesting.md).

## Requirements

### [X] Nesting property

**Description:** (P3) The Part's **Nesting** composite has:
- **Nest Method:** None, **Grid**, **Iso Grid**, **Manual**, **Point List**.
- **Rows** and **Columns:** number of copies in each direction (Grid, Iso Grid).
- **Spacing:** distance between the outermost toolpaths of the active (enabled) MOPs of the Part, not centre to centre. Disabling MOPs changes the extent and therefore the spacing after regeneration.
- **Grid Order:** direction of layout, such as Right Up (copies go to the right, then up to the next row); the eight combinations of first direction and second direction.
- **Grid Alternate:** true reverses direction on every other row or column (according to Grid Order); false keeps the direction with a rapid back to the start of each.
- **Point List ID:** ID of a point list entity, for Nest Method Point List.
- **GCode Order:** see below.
- **Nesting Item collection** (Advanced view; used by Manual): list of copy positions and their order.
The nest coordinates are relative to the drawing origin or the Machining Origin of the Part or Machining options (shown as a red cross).

**Acceptance:** Grid with 2 rows, 3 columns and spacing 5 produces 6 copies with 5 units between the outermost toolpaths of neighbouring copies.

### [X] Grid and Iso Grid

**Description:** (P3) **Grid** places copies in rows and columns. **Iso Grid** additionally shifts every second row or column by half the pitch (horizontal shift when rows, vertical shift when columns, according to Grid Order), giving a staggered layout. Copies are shown as dotted outlines (in the cut-width colour) with a red triangle at the centre of each; the Part must be selected in the tree for the outlines to appear; Show Cut Widths helps judging gaps.

**Acceptance:** Iso Grid rows alternate offset by half the pitch.

### [~] Manual positioning

**Description:** (P3) Dragging the red triangle of a copy in the view moves it and switches Nest Method to Manual. Moving the original copy only moves its display marker (it no longer appears machined): only the nested copies are output. The Nesting Item collection editor (Advanced view, Manual method) has Add and Delete buttons, up and down arrows to change the machining order, and X, Y coordinate fields.

**Acceptance:** after dragging copy 3, the editor shows its new coordinates and Nest Method is Manual.

### [X] Point-list nesting

**Description:** (P3) Nest Method Point List takes one copy position per point of the point list. The point coordinates are offsets of the part origin. Use when you need centre to centre distances, positions computed in a spreadsheet (point list editor accepts pasted data, see [cad-entities.md](cad-entities.md)), or several Parts with the same pattern: share one point list across Parts so copies line up even when the Parts' toolpath extents differ. The Part context command **Nest to point list** creates a point list from the current nest positions, to assign to other Parts.

**Acceptance:** two Parts, one with a small rectangle, using the same point list place their copies at identical positions; the same Parts with Grid and the same spacing do not.

### [X] GCode order

**Description:** (P3) **GCode Order** controls how nested MOPs are ordered:
- **Auto:** consecutive MOPs with the same tool number are output once per nest copy, then the next group follows (needs a tool change); minimizes tool changes.
- **Nest Each MOP:** each MOP is output at every nest location before the next MOP.
- **All MOPs Per Copy:** all MOPs of the Part are output at one nest location before moving on to the next location.
Example: Pocket1 and Profile1 with the same 8 mm tool, Drill1 with a 2 mm tool: Auto gives Pocket and Profile at each copy then the tool change, then Drill at each copy.

**Acceptance:** with 2 copies and Auto, the gcode has exactly one tool change to the drill; with All MOPs Per Copy it has one per copy.

### [X] Nesting with a rotary axis

**Description:** (P3) Repeating the same machining at different angles about a rotary 4th axis: a point list with as many points as copies, all at (0,0,0), set as nest points; the same toolpath is repeated at one place. A gcode block that rotates the axis is put in the **Custom MOP Footer** of the last MOP in the Part: retract to clearance, switch to relative mode, rotate the axis by the step angle (360 / copies), return to absolute mode. Example for six grooves on a 50 mm shaft: stock surface 25 (Z=0 at the rotary axis), the footer `G0 Z30`, `G91`, `G0 A60`, `G90`. An NC File MOP ([cam-ncfile-backplot.md](cam-ncfile-backplot.md)) can hold such rotation code as an alternative. The result is not visible in the CutSense view, only in controller simulation.

**Acceptance:** six copies produce six identical groove passes with the footer block between them.

### [X] Statistics and time

**Description:** (P3) For nested Parts, the machining time estimate in the message window is for a single instance ([ui-workspace.md](ui-workspace.md)).

**Acceptance:** a Part with 4 copies reports the single-copy duration.

## Open Questions

- Grid Order full list of values is not given in the reference beyond the "Right Up" example; CutSense defines the eight combinations (Right/Left then Up/Down, Up/Down then Right/Left).
