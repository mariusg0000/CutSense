# CAD entities

WHAT: Defines the drawable entity types, their properties, how each is drawn and edited with the mouse, and the helper drawing commands that create derived geometry.
HOW: Every entity is a typed object with a unique ID ([document-model.md](document-model.md)), a Tag and a Transform. Toolpath generation converts any entity to polylines internally, because polylines map directly to feed and arc moves. Edit commands are in [cad-editing.md](cad-editing.md); meshes and bitmaps in [cad-surface-bitmap.md](cad-surface-bitmap.md); script entities in [cad-scripting.md](cad-scripting.md).

## Scope

Entity data and the interactive draw/edit gestures. Entities live in layers. Common drawing-command mechanics (prompts, Enter/middle click to confirm, Esc to cancel, snapping) are in [ui-workspace.md](ui-workspace.md) and [ui-viewport.md](ui-viewport.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cad-drawing-editing.md](../implemented/cad-drawing-editing.md)

## Requirements

### [ ] Common entity properties

**Description:** (P1) Every entity has:
- **Tag:** general purpose multi-line text for notes or parameter data.
- **Transform:** 4 x 4 matrix applied to the entity for rotation, translation and scaling about all three axes; identity means no transformation. The matrix is applied when the entity is drawn, measured, or used as a source. It is shown in the property grid as a 4 x 4 editor. Commands in [cad-editing.md](cad-editing.md) either change the stored coordinates or, for the "apply transformations" command, bake the matrix into the geometry.
- **Visible:** display-only flag; see [document-model.md](document-model.md#-entity-visibility).
- **Group:** the group the entity belongs to, if any; see [document-model.md](document-model.md#-groups).
- ID, layer and type (read-only).
- Double click on an entity in the view enters its edit mode (below). Enter or middle click accepts, Esc cancels.

**Acceptance:** a circle with a translation matrix draws at the translated place, and snapping uses the transformed positions.

### [ ] Polyline

**Description:** (P1) A sequence of points with X, Y, Z and a bulge value, forming straight and circular arc segments. Properties:
- **Closed:** true or false. Open polylines have two ends and no inside or outside. Closed polylines have a defined inside and outside. A polyline whose first and last points coincide is not automatically closed: the Closed flag must be set, otherwise results are undefined.
- **Points:** collection editor (ellipsis) with X, Y, Z, Bulge per row. Bulge is tan(sweep/4); 0 is a straight line; positive is counter-clockwise.
- Tag, Transform.
- **Draw:** left click places points; Enter or middle click finishes open; clicking the first point or pressing C closes it; Esc cancels. Typed coordinates are accepted at the prompt.
- **Edit:** double click shows the control points as draggable markers (same as Edit - Polyline - Edit).
- A Z value that differs between points yields a 3D polyline; 2D operations use only X and Y unless stated.

**Acceptance:** a polyline with bulge 1 on one segment is a half-circle; dragging a point in edit mode moves only that point and its adjacent segment ends.

### [ ] Line

**Description:** (P1) Like a polyline but only straight segments, with several points, no bulge. Drawn like a polyline; double click enters the same point edit mode. Lines are accepted as operation sources like open polylines.

**Acceptance:** a line cannot be given a bulge; converting to a polyline preserves the points.

### [ ] Circle

**Description:** (P1) Properties: **Center**, **Diameter**, Tag, Transform.
- **Draw:** click for the centre, move to define the radius, click to finish.
- **Edit:** double click; drag the centre marker to move the circle; drag a point on the circumference to change the diameter.

**Acceptance:** a circle's diameter edited in the grid changes the radius to half; the circle grows around its centre.

### [ ] Arc

**Description:** (P1) Properties: **Center**, **Radius**, **Start** (angle of the first arc point, degrees, 0 along +X), **Sweep** (angle from first to second point, positive counter-clockwise, negative clockwise), Tag, Transform.
- **Draw:** click the two end points, then click to place the centre. While drawing or editing, holding Shift inverts the arc direction when moving the centre.
- **Edit:** double click; the centre, start and end can be dragged.

**Acceptance:** an arc with Start 0, Sweep 90, Radius 10 runs from (10, 0) to (0, 10) around its centre; a negative sweep runs the other way.

### [ ] Rectangle

**Description:** (P1) Properties: **Lower Left**, **Width**, **Height**, **Corner Radius** (rounded corners), Tag, Transform.
- **Draw:** click one corner, move to define the diagonal, click to finish.
- **Edit:** double click; dragging a corner point moves it while the shape stays rectangular.
- Converting a rectangle to a polyline (Edit - Convert) gives a new ID and arc segments for rounded corners.

**Acceptance:** Corner Radius 0 gives four straight segments; a positive radius gives four arcs of that radius.

### [ ] Point list

**Description:** (P1) A set of points, mainly drill positions. Properties: **Points** (collection of X, Y, Z), Tag, Transform.
- **Draw:** each left click adds a point; Enter or middle click finishes.
- **Edit:** double click on a point; drag the square markers to move points; click empty space to add a point; Enter or middle click accepts; Esc cancels. The collection editor (ellipsis) shows a table: delete a row with Delete, type exact X, Y, Z, add a point on the bottom row marked `*`, and cut, copy and paste rows as tab-delimited text (spreadsheet compatible).
- Edit - Explode splits a multi-point list into single point lists.
- Generators (Draw - Points, P1) create point lists from existing geometry:
  - **Divide Geometry:** evenly divides a selected shape into a given number of parts and puts a point at each division (bolt hole patterns).
  - **Step Around Geometry:** point at given distances around a selected shape.
  - **Fill Geometry:** fills a closed shape with a grid of points.
  - **Offset Fill Geometry:** fills a closed shape where alternate rows are offset by half the step distance.
  - **Centers:** a point at the centre of each selected object.
  - **Extents:** points at the extremities and centre of the bounding rectangle of each selected object.

**Acceptance:** Divide Geometry with 6 on a circle gives 6 evenly spaced points on it; Offset Fill rows alternate by half the step.

### [ ] Text

**Description:** (P1) A text entity is converted to outline polylines (with arcs where the font allows) when used as a source or when exploded. Properties:
- **Text:** the string; the ellipsis opens a multi-line editor.
- **Font:** font name. **Regular**, **Bold**, **Italic**: style flags.
- **Height:** text height in drawing units, based on the em square, so the visible height of glyphs depends on the font. For exact dimensions, resize the converted outline with Edit - Resize.
- **Char Space:** scale of the width reserved per character (default 1; 2 doubles the spacing, not the characters).
- **Line Space:** scale of the distance between lines (default 1).
- **Location:** the alignment point (the only one in P1).
- **Text Alignment Horizontal:** Left, Center or Right relative to Location. **Text Alignment Vertical:** Top, Center or Bottom relative to Location; Bottom means the text baseline.
- Tag, Transform.
- **Draw:** the Text command asks for the location (click) and opens a text dialog; the command repeats until cancelled. Double click on a text entity reopens the dialog.
- Fonts are system fonts; the text-to-polyline curve tolerance is a configuration option ([config-system.md](config-system.md)). Lettering engraved with a Pocket should be converted to polylines or regions first only when the font is not outline-based.

**Acceptance:** Text Alignment Horizontal Center puts the text centred about Location; changing Char Space to 2 widens the gaps but not the glyphs.

### [ ] Region

**Description:** (P1) A closed outer shape with any number of closed inner holes. Created from a selection of outer and inner closed shapes using Edit - Convert - To Region (Ctrl+I). Regions are accepted as sources by Pocket, Profile, and Engrave. Regions can be exploded back into polylines, and are the output of the boolean commands in [cad-editing.md](cad-editing.md).

**Acceptance:** selecting a square with a smaller circle inside and converting yields one region; pocketing it leaves an island at the circle.

### [ ] Spline

**Description:** (P1) A NURBS curve defined by control points and weights.
- **Draw:** left clicks place the control points; Enter or middle click finishes; Esc cancels.
- **Edit:** double click shows control points (circles) and curvature handles (squares); dragging a handle changes the curve locally. While moving a control point, holding Ctrl temporarily breaks the link to its handles.
- When used as an operation source the spline is approximated by a polyline using the spline step setting (configuration), and converted by Edit - Convert - To Polyline.

**Acceptance:** a spline through three clicks is a smooth curve; Ctrl-dragging a control point does not move its handles.

### [ ] Surface (mesh entity)

**Description:** (P2) A triangle mesh from STL, 3DS or RAW files or created from the commands in [cad-surface-bitmap.md](cad-surface-bitmap.md). Described there.

**Acceptance:** see [cad-surface-bitmap.md](cad-surface-bitmap.md).

### [ ] Script object and bitmap object

**Description:** (P2 bitmap, P3 script) Entity types specified in [cad-surface-bitmap.md](cad-surface-bitmap.md) and [cad-scripting.md](cad-scripting.md); they share the common properties above.

**Acceptance:** both appear in the Draw menu and the tree with their own icons.

### [ ] Tangent line

**Description:** (P1) Draw - More - Tangent. The user moves over a first circle, arc, or arc segment of a polyline; the line end follows and sticks to that curve, a click fixes it (the point slides along the curve according to the line orientation). Moving over a second curve shows a triangle marker at the nearest tangent point; a click on the marker finishes the line. Snapping to grid may be switched off to feel the attraction.

**Acceptance:** between two circles the new line is tangent to both at the picked ends.

### [ ] Flat spiral

**Description:** (P2) Draw - More - Flat Spiral. A dialog asks for **Stepover** (distance between turns, drawing units) and **Direction** (CW or CCW). Then the user clicks the centre and then a point for the outer radius as for a circle. The result is a polyline of arcs.

**Acceptance:** with stepover 2, adjacent turns are 2 units apart along a radius.

### [ ] Spiral path

**Description:** (P2) Draw - More - Spiral Path. For a selected shape (the path), a dialog asks for Stepover, Direction and the spiral **Radius**; a spiral-shaped curve running along the path is created. Used with an Engrave operation for removing material with less tool load.

**Acceptance:** the spiral follows a straight line path as a train of loops of the given radius.

### [ ] Trochoidal path

**Description:** (P2) Draw - More - Trochoidal Path. Same inputs as Spiral Path, but the result is a series of arcs travelling along the path rather than a continuous spiral. Combined with an Engrave operation it gives quick slotting with low tool load.

**Acceptance:** the generated path advances by the stepover each arc and stays within the radius of the selected path.

### [ ] Ellipse

**Description:** (P1) Draw - More - Ellipse. The user draws a bounding rectangle with the mouse; the result is a polyline of arcs and lines approximating the ellipse. The result has no ellipse parameters afterwards.

**Acceptance:** the polyline touches the midpoints of the four rectangle sides.

### [ ] Region fill patterns

**Description:** (P2 as drawing command, P1 inside Pocket) Fill closed shapes, regions, or polylines with a pattern of lines (Draw - Fill Region). Parameters: **Margin** (distance away from source shapes where fill lines stop; the tool radius in pocketing) and **Step Over** (distance between fill lines; the stepover distance in pocketing). Patterns:
- **Inside Offsets:** progressive offsets from holes outwards.
- **Outside Offsets:** progressive offsets from the outer shape inwards.
- **Inside + Outside Offsets:** outside-in offsets unioned with inside-out offsets.
- **Horizontal Hatch** and **Vertical Hatch:** parallel line fills.
The same fill generator is used by Pocket and 3D waterline roughing ([cam-toolpath-features.md](cam-toolpath-features.md)) and can be used on its own to create artwork or engraving paths.

**Acceptance:** an outside-offset fill of a square with margin 1 and step 2 yields concentric squares 1, 3, 5 ... units from the edge.

## Open Questions

- Spiral and trochoidal path parameter names beyond Stepover, Direction and Radius are not documented by the reference product; CutSense uses these names.
