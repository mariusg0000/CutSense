# CAD editing

WHAT: Defines commands that change or derive geometry: move, resize, rotate, align, mirror, arrays, centring, the transform matrix, boolean and offset operations, explode/join, and polyline and point-list editing.
HOW: Commands act on the current selection and use the prompt-driven interaction model of [ui-workspace.md](ui-workspace.md). Results that derive new shapes are created in the active layer with new IDs; commands that modify shapes keep their IDs. Entity types are in [cad-entities.md](cad-entities.md).

## Scope

2D and 3D transformations on any entity, plus 2D shape operations on polylines, regions, circles, arcs, rectangles, lines, and text outlines. Mesh-specific operations are in [cad-surface-bitmap.md](cad-surface-bitmap.md). All commands are undoable ([document-model.md](document-model.md)).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cad-drawing-editing.md](../implemented/cad-drawing-editing.md)

## Requirements

### [ ] Move

**Description:** (P1)
- **Freehand:** Shift plus drag moves the selection.
- **Keyboard:** Shift plus arrow keys moves by one minor grid unit (1 mm or 1/16 in by default); Shift+Ctrl plus arrows moves by one major grid unit (10 mm or 1 in by default). Grid units are configuration values.
- **Move command** (Ctrl+M): choose a source point, then a destination point; both snap to object points.
- **Three-point move:** while choosing source points, Ctrl+click allows up to three source points (marked red, green, blue). With one point it is a plain move. With two, the first destination is the new place of point 1 and the second destination defines a line on which point 2 will lie, so the move includes a rotation in the XY plane. With three, the third destination defines a plane on which point 3 lies, giving a full 3D placement (for example aligning a mesh to a mounting plate by three bolt hole centres). (P2 for the three-point 3D case; P1 for up to two points.)

**Acceptance:** moving point A to point B puts A exactly at B; with two points, the line from the moved point 1 to the moved point 2 passes through the second destination.

### [ ] Resize

**Description:** (P1) Command Resize (Ctrl+E) opens a dialog with one row per axis (X, Y, Z):
- A checkbox per axis; unticked axes keep their size.
- **Original Size** (read-only extents of the selection), **New Size**, and **Percent** columns; editing one updates the other.
- **Preserve aspect ratio:** changing one enabled axis scales the other enabled axes by the same factor.
- Shortcut buttons: 100% (restore), mm to inches, inches to mm.
- **Apply** performs the resize about the selection's reference point. Resizing changes coordinates, not the drawing unit label.

**Acceptance:** entering 25.4 percent factor via "mm to inches" on a 100 mm line gives 3.937 units; unticked Z leaves Z unchanged.

### [ ] Rotate

**Description:** (P1) Command Rotate (Ctrl+R):
1. Prompt for the centre of rotation.
2. Prompt for a reference angle point; the middle mouse button skips this and uses 0 degrees (+X). A reference allows rotating by an angle measured from an existing edge.
3. Moving the mouse around the centre sets the angle in the plane of the view; a click applies it.
- With Snap to grid active the angle snaps to multiples of 30 and 45 degrees.
- Pressing X, Y or Z while rotating selects the rotation axis; the angle is still taken from the mouse in the view plane. Rotating 180 degrees about Y mirrors an object.
- Freehand rotation (P2): Shift with the view rotation gesture rotates the selected objects about the origin without snapping, mainly for artistic placement of 3D models.

**Acceptance:** rotating a line along +X by 90 degrees about its start gives a line along +Y; Esc leaves the entities unchanged.

### [ ] Align

**Description:** (P1) Command Align (Ctrl+L) opens a window with three columns, one per axis. For each axis choose which point of the selection bounding box is aligned (for example Min, Centre, Max) or None, and enter the target coordinate; Apply moves the selection so that the chosen points land on the entered coordinates. Axes with None are untouched.

**Acceptance:** aligning Min X to 10 and Min Y to 10 puts a rectangle's lower-left at (10, 10) and leaves Z unchanged.

### [ ] Mirror

**Description:** (P1) Creates a mirrored copy of the selected objects about a line given by two clicked points. Shift constrains the line to the angles 0, 30, 45, 60, 90 degrees in each quadrant. The original objects are kept.

**Acceptance:** mirroring about the Y axis maps (5, 3) to (-5, 3).

### [ ] Array copy

**Description:** (P1) Command Array Copy prompts for the number of copies (not counting the original), then an offset per copy as `X,Y,Z` (Z optional, 0 assumed) with an optional fourth number **scale**. Copy n (1-based) is offset by n times the offset and scaled by 1+(scale-1)*n. For example `0,1,0,0.9` gives copies at 90%, 80%, 70% of the original size, each offset one more unit along Y.

**Acceptance:** 3 copies with `10,0` give copies at x offsets 10, 20, 30; the original is untouched.

### [ ] Polar array copy

**Description:** (P1) Command Polar Array Copy prompts for the centre point, the number of copies (excluding the original), and an angle offset per copy about X, Y, Z as `X,Y,Z` degrees (Z optional). Rotation follows the right hand rule about the positive axis. Twelve evenly spaced objects use 11 copies and `0,0,30`.

**Acceptance:** 11 copies of 0,0,30 around the origin place the twelfth object at 330 degrees and none overlap.

### [ ] Centring

**Description:** (P1) Transform - Center moves the selection so it is centred on the drawing origin, either by **Center (Extents)** (centre of the bounding rectangle) or **Center (Of Points)** (average of all control points).

**Acceptance:** an asymmetric polyline centred by Extents has its bounding box symmetric about the origin; by Of Points its control point average is (0,0).

### [ ] Transform matrix editor

**Description:** (P1) The ellipsis of an entity's Transform property opens an editor with the 4 x 4 matrix, an operation drop-down (Rotate, Scale, Translate), an Axis choice, an amount, an **Apply** button (each Apply is applied in sequence, so several steps can be combined), and an **Identity** button to reset. Positive rotations follow the right hand rule about the positive axis (Z comes out of the screen toward the viewer).

**Acceptance:** rotate 90 about Z then translate X 10 gives the matrix of that composition; Identity restores no transformation.

### [ ] Apply transformations

**Description:** (P1) Changing the Transform matrix does not change other properties; transformed values are computed when needed (for example in toolpath generation). View - Apply Transformations bakes the matrix into the entity's own properties (circle centre and diameter, polyline points, ...) and resets the matrix to Identity. The configuration option **Auto Apply Transformations** applies this automatically after operations that would otherwise leave stale matrices ([config-system.md](config-system.md)).

**Acceptance:** after Apply Transformations a translated circle shows the new centre in the grid and identity as its matrix.

### [ ] Explode

**Description:** (P1) Replaces an entity with its parts: a polyline becomes line and arc entities; a point list becomes single point lists; a text entity becomes one region per letter; a region becomes its outer and inner polylines. Results receive new IDs.

**Acceptance:** exploding a rectangle polyline of four segments gives four lines.

### [ ] Join

**Description:** (P1) Command Join (Ctrl+J) joins selected entities into polylines. It prompts for a join tolerance in drawing units: end points closer than that are joined. Closed result when the chain returns to its start.

**Acceptance:** four lines whose ends are within the tolerance become one closed polyline; ends beyond the tolerance stay separate.

### [ ] Offset

**Description:** (P1) Creates a polyline offset from the selected shape by a distance; positive offsets lie outside the shape, negative inside.

**Acceptance:** offsetting a 10 x 10 square by +1 gives a 12 x 12 outline with rounded or mitred corners according to the tool settings of the geometry kernel; by -1 gives 8 x 8.

### [ ] Open offset

**Description:** (P1) Offsetting an open polyline with Offset gives another open shape; Open Offset instead gives a closed shape that completely encloses the source at the given distance (a slot or a PCB track around a centre line). The result may loop on itself; Break at intersections followed by deleting unwanted segments cleans it.

**Acceptance:** an open offset of a straight line of length L at distance d is a closed stadium shape of length L+2d and width 2d.

### [ ] Boolean operations

**Description:** (P1)
- **Union** (Ctrl+U): replaces the selected shapes by the outer boundary of their union.
- **Subtract:** subtracts closed shapes from other closed shapes.
- **Intersection:** works on the first two selected objects.
- **Trim:** deletes the parts of objects lying inside or outside selected trimming objects.
Results are polylines or regions; originals are removed except for Trim operands.

**Acceptance:** union of two overlapping circles gives one closed polyline; intersection of the same gives the lens.

### [ ] Fillet

**Description:** (P1) Inserts arc fillets of a given radius into selected shapes between adjacent straight segments. To fillet between separate lines, join them first.

**Acceptance:** filleting a right-angle corner with radius r gives an arc of radius r tangent to both segments.

### [ ] Intersection points and break at intersections

**Description:** (P1) **Intersection Points** adds a point list with a point at each intersection of the selected shapes, as snap targets. **Break At Intersections** (Ctrl+B) splits the selected shapes at their mutual intersection points.

**Acceptance:** two crossing lines yield one intersection point and four line pieces after Break At Intersections.

### [ ] Convert

**Description:** (P1) Edit - Convert: **To Region** (Ctrl+I) from selected outer and inner closed shapes; **To Polylines** (Ctrl+P) turns circles, arcs, rectangles, splines, text outlines and lines into polylines. Converted entities get new IDs; MOPs still reference the old ID until reassigned (see [document-model.md](document-model.md)).

**Acceptance:** converting a circle yields a closed polyline made of arcs.

### [ ] Polyline edit commands

**Description:** (P1) Edit - Polyline submenu:
- **Edit:** drag control points of selected polylines; also entered by double click.
- **Reverse:** reverses the order of points. For open polylines this switches the side from which a profile toolpath is offset, as an alternative to flipping the Inside/Outside setting of the MOP.
- **Clean:** removes duplicate points.
- **Break at points:** select polylines and point lists, then break the polylines at the listed points.
- **Set start point:** changes the first control point of a closed polyline (the start point of toolpaths).
- **Arc Fit:** asks for an Arc Fit Tolerance (maximum deviation in drawing units) and replaces runs of small segments by single arcs where all points are within the tolerance. Larger tolerance, fewer segments, more deviation.
- **Remove overlaps:** removes back-tracking segments (compressed Z-shaped overlaps, typical in bitmap-vectorized drawings) in a copy placed in the active layer. A MOP using the original needs its source reselected. Toolpath generation also removes back tracks before offsetting automatically (configuration option Offset Backtrack Check, default true).

**Acceptance:** Arc Fit on a polyline sampled from a circle with tolerance 0.01 gives a few arcs; Reverse on an open polyline swaps the profile side.

### [ ] Point list editing

**Description:** (P1) Specified with the point list entity in [cad-entities.md](cad-entities.md): drag markers, add by click, delete and type coordinates in the collection editor, paste tab-delimited data, Explode.

**Acceptance:** pasting two tab-separated lines from a spreadsheet adds two points.

### [ ] Measure and extents

**Description:** (P1) Measure (key M, see [ui-workspace.md](ui-workspace.md)) reports the distance and delta X/Y/Z between two picked points in the message window. Extremas of a selection (min and max X, Y, Z, width, height) are reported by a command in the Tools menu ([utilities-tools.md](utilities-tools.md)).

**Acceptance:** measuring (0,0) to (3,4) reports a distance of 5.

## Open Questions

- The reference product states Intersection works only on the first two objects; CutSense keeps this limit in P1.
- Fillet only between straight segments in P1; arcs may be added later.
