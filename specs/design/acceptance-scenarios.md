# Acceptance scenarios

WHAT: End-to-end scenarios, each a complete small job from drawing to gcode, that a conforming implementation must reproduce, with the concrete inputs and observable results.
HOW: Scenarios exercise requirements across the other design documents; each lists the phase it needs, the steps with exact values, and the checks. They are the basis for the end-to-end tests. Numbers are checkable arithmetic (levels, counts, units); exact toolpath coordinates are compared against golden files produced and reviewed once the first implementation exists.

## Scope

Nine scenarios, eight general end-to-end jobs and one for V-Carve. They cover P1 (scenarios 1 to 5 and 9), P2 (6 to 8), and name the P3 pieces they could use. Single-feature acceptance criteria stay in the feature documents.

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cam-p1-operations.md](../implemented/cam-p1-operations.md)

## Requirements

### [ ] Scenario 1: stepper mounting plate (P1)

**Description:** A plate for a motor with a raised circular area, a shaft hole, and four bolt holes, in inches. Steps:
1. New drawing; switch units to inches, answer No to "make default" and Yes in a second run ([document-model.md](document-model.md)); show axis and grid; zoom to actual size.
2. Circle centred (0, 0), diameter 1.5; circle centred (0, 0), diameter 0.5 (centre and second point or typed values).
3. Rectangle with lower left (0, 0) and upper right (5, 2.375), then Centre (Extents) so the extents are centred on the origin.
4. Point list with (0.928, 0.928), (0.928, -0.928), (-0.928, -0.928), (-0.928, 0.928), made by clicking and by editing the Points collection; alternative with a 1.856 square and snap to its corners, then delete the square.
5. Pocket on the 1.5 circle: Tool Diameter 0.125, Stock Surface 0, Depth Increment 0.02, Target Depth -0.064, Cut Feedrate 7, Plunge Feedrate 2, Clearance Plane 0.1.
6. Profile (Inside) on the 0.5 circle: Tool Diameter 0.125, Stock Surface -0.064, Depth Increment 0.02, Target Depth -0.51, same feeds and clearance.
7. Drill on the point list: Tool Diameter 0.125, Stock Surface 0, Target Depth -0.51, Cut Feedrate 7, Plunge Feedrate 4, Clearance Plane 0.1, Drilling Method SpiralMill_CW, Hole Diameter 0.1406.
8. Generate toolpaths, view from the XZ plane, Produce Gcode with Arc Center Mode checked.

**Acceptance:**
- The circle objects report Center 0,0,0 and Diameter 1.5 and 0.5; the rectangle extents are symmetric about the origin (width 5, height 2.375).
- The pocket toolpath has exactly 4 cutting levels at Z = -0.02, -0.04, -0.06, -0.064; Z = 0 is the stock surface line in the XZ view.
- The profile has 23 levels: the first at -0.084, the last at -0.51.
- Entering a Target Depth above the stock surface gives a warning in the message window and the Target Depth is clamped to the stock surface.
- Each of the four holes is a spiral of diameter 0.1406 (cutter centre path radius (0.1406 - 0.125) / 2 at the final pass), clockwise, down to -0.51.
- Gcode: units G20, a tool change to tool 1 (all three MOPs use the same tool diameter), operation names as comments, arcs with I and J per the Arc Center Mode.
- Two runs of Produce Gcode give identical files. The suggested file name is the drawing's name with the default extension.

**Rationale:** one job touching drawing, units, pockets, profiles, drilling, and posting is the shortest route to prove the core pipeline.

### [ ] Scenario 2: outline and inner hole with Paste format (P1, P3 for the generator)

**Description:** Generate a closed outline (in the reference, a toothed timing pulley from a toolkit plugin, P3; in P1 use any closed polyline, for example a 60-point star made with Polar Array or a circle with 20 notches). Profile on the outline: Tool Diameter 2, Depth Increment 0.5, Target Depth -5, Cut Feedrate 200, Plunge Feedrate 100, Clearance Plane 1.5 (Advanced view). Circle at the origin, diameter 8; copy Profile1, select the second Profile, Paste format (Shift+Ctrl+V); set Inside / Outside to Inside; generate; produce gcode. Rotate the view with each Rotation Mode setting; reset the view.

**Acceptance:** both profiles have 10 levels (5 / 0.5) ending at -5; the outer profile cuts outside and the inner inside, so the toolpath of the hole has radius 3 (4 - 1); Paste format kept the name and source IDs of the target; the view reset (Alt+double click) restores the default view; Clearance Plane is hidden in the basic view and visible in Advanced.

### [ ] Scenario 3: pocket, island pocket, and cut widths (P1)

**Description:** Open a DXF containing a closed polyline (a heart); if the file holds line segments, select all and Convert To - Polyline (Ctrl+P). Draw a free-hand closed polyline around it (press C to close), move with Shift+drag, offset by a signed distance (positive outside, negative inside), rotate with Ctrl+R and the X, Y, Z axis keys. Pocket on the heart with Depth Increment, Final Depth Increment 0.1, and Roughing Clearance small positive; then negative Roughing Clearance. Select the two outer polylines and add a second pocket, copy with Paste format. Switch Show cut widths on. Rename a MOP with F2 and drag to reorder; produce gcode.

**Acceptance:** the island pocket's toolpath exists only between the two outer curves; with three concentric shapes selected, one Pocket gives a pocket within an island within a pocket; with Final Depth Increment 0.1 the bottom pass removes exactly 0.1 of stock (the last level is 0.1 above the Target Depth) as in [cam-operations-common.md](cam-operations-common.md); a negative Roughing Clearance over-cuts the geometry by that amount; Show cut widths shades cleared area and inside corners remain unshaded where the tool radius cannot reach; renamed MOPs appear as comments in the gcode in the new tree order; the name check warns on parentheses or sanitises them ([gcode-postprocessor.md](gcode-postprocessor.md)).

### [ ] Scenario 4: drilling pattern from text (P1, P2 for fonts)

**Description:** Insert text (height 200, symbol font), select it and run Draw - Point List - Offset Fill Geometry with step 2; hide the default layer; add a Drill on the point lists with Tool Diameter 1.5, Target Depth -3; produce gcode from the Machining folder context menu. Also try Step Around Geometry on a polyline to get points at a given distance.

**Acceptance:** all points lie inside the glyph (none inside holes of regions or text); neighbouring points are 2 apart in the pattern; the drill output has one hole per point, each to Z = -3, and when the Drilling Method is a canned cycle the hole order is optimised per the MOP's optimisation setting ([cam-operations-2d.md](cam-operations-2d.md)); hiding the layer does not delete geometry or the MOP.

### [ ] Scenario 5: text engraving (P1)

**Description:** Draw - Text with a multi-line editor; the command repeats until Cancel when Repeat Commands is on (and does not when off); double click to edit the text later; select the text, Machining - Engrave with Depth Increment 0.3 and Tool Profile V-Cutter; generate toolpaths and produce gcode.

**Acceptance:** with the default style's Auto Target Depth and a V-Cutter, the Target Depth is one Depth Increment below the stock surface (-0.3); an engrave MOP on text with a stick font follows the centre line; Repeat Commands off ends the command after one text.

### [ ] Scenario 6: heightmap from a bitmap (P2)

**Description:** Insert a bitmap, run the Heightmap generator with Invert off, XSize 100, YSize 0, XStep 0, YStep 0.75, ZMax 0, ZMin -10, then Generate. An Engrave MOP linked to the resulting 3D line is created automatically. Repeat with Draw - Surface - From Bitmap and a 3D Profile as the alternative. Create a point cloud from the line with Draw - Point List - Step Around Geometry (step 1) and export to DXF.

**Acceptance:** the line's Z values lie between -10 (darkest, deepest unless Invert) and 0; Y size follows the bitmap's aspect ratio; scan line spacing is 0.75; with ClearPrevious on, a second generation replaces the first; the Engrave MOP's depth comes from the line, and Depth Increment cuts it in several passes; the DXF contains the points ([io-formats.md](io-formats.md), [cad-surface-bitmap.md](cad-surface-bitmap.md)).

### [ ] Scenario 7: 3D profile with waterline rough and scanline finish (P2)

**Description:** Open an STL, resize to a fixed height, rotate so the model faces +Z, align (X Left = 0, Y Bottom = 0, Z Upper = -0.5; second run Z Center = 0 with a Stock Surface equal to the stock height). Roughing: Profile 3D Method Waterline Rough, Depth Increment 3, Lead In Move Spiral 3 degrees, Roughing Clearance 1, Stock Surface 0, Target Depth -50, Tool Diameter 6, End Mill, StepOver 0.5, Plane Slice Only off; Machining options: Rebuild Toolpath Before Post Prompt, Fast Plunge Height 0.2, Toolpath Visibility Selected Only. Finish: Vertical, then Horizontal, Depth Increment 0, Roughing Clearance 0, StepOver 0.1, Resolution 0.1, Tool Diameter 3, Ball Nose. Boundary Margin 2 and Boundary Taper 3 as an extra check.

**Acceptance:** the roughing levels are at multiples of 3 down to -50 and leave 1 unit of stock; the finishing pass leaves none on the model; Ball Nose finishing adjusts the path for the tool radius while Waterline Rough does not depend on the tool profile; with Prompt, No keeps the last toolpaths; Toolpath Visibility Selected Only shows only the selected MOP; if the imported mesh is invisible next to the stock, hiding the stock then Zoom to fit reveals it ([cam-operations-3d.md](cam-operations-3d.md)).

### [ ] Scenario 8: back face machining and manual 3D tabs (P2)

**Description:** Copy the Part of scenario 7 and set Back Face true, Back Face Zero Z 0 (table-referenced) or the lowest model Z (stock-referenced, for a model about 100 tall: -100), Flip Axis X then Y. Create a layer for tabs; circle at the origin of the tab diameter; Draw - Surface - Extrude with a height spanning the model plus margin and an Arc Expand Tolerance; Centre (Extents); position copies around the model; add them to the MOP with Select Drawing Objects; set Boundary Method Selected Shapes and the main surface's ID in Boundary Shape IDs.

**Acceptance:** the back face toolpaths appear in the machined orientation (flipped about the chosen axis, about Z = 0 or the Back Face Zero Z plane); the cylinders stay as uncut columns and the boundary excludes their outer ends; a smaller Arc Expand Tolerance gives more facets ([cam-operations-3d.md](cam-operations-3d.md), [cad-surface-bitmap.md](cad-surface-bitmap.md)).

### [ ] Scenario 9: V-carved lettering and inlay (P1)

**Description:** A 90 degree V cutter (Tool Diameter 12) in the tool library. Text "OI" (height 40): V-Carve with Stock Surface 0, Target Depth -6, Depth Increment 0, Tolerance 0.01; then a 20 wide, 40 long rectangle V-Carve with Target Depth -3 and Flat Bottom Clearing None, then Same Tool, then Flat Areas to Geometry followed by a Pocket with a 4 mm end mill on the result; then the text as Female (Target Depth -3) and, from the mirrored text with Margin 8 and Inlay Gap 0.2, as Male. Produce gcode for each.

**Acceptance:**
- The text carve has no plunge move except for the ring of the "O" (one plunge); the "I" begins at Z=0 at a corner and the counter of the "O" is not cut.
- Along the stroke centre, Z equals minus half the stroke width (90 degree cutter), never below -6; a stroke wider than 12 is limited at -6 with a message about the cutter limit.
- With None the point (5, 20) of the 20 x 40 rectangle is not cleared; with Same Tool it is; the Flat Areas region is 14 x 34.
- The Female floor is flat at -3; the Male groove depth is at most 2.8.
- The gcode of every case contains only G0 and G1 moves, identical on repeated runs ([cam-operations-vcarve.md](cam-operations-vcarve.md)).

## Open Questions

- Golden gcode files are created from the first accepted implementation, reviewed by the user, and then frozen.
