# CAD editing

WHAT: Commands that change or derive geometry: move, resize, rotate, align, mirror, arrays, centring, transform matrix, shape operations, polyline edits, point-list generators and measure.
HOW: Core commands act on the current selection through the workspace as one undoable change per command; the App maps menus, prompts, dialogs and mouse tools onto them. Commands that modify entities keep their IDs; commands that derive new shapes create them in the active layer with new IDs. Entity definitions: [entities](entities.md). Mesh-specific operations: [surface-bitmap](surface-bitmap.md).

## Scope

2D and 3D transformations on any entity, plus 2D shape operations on polylines, regions, circles, arcs, rectangles, lines and text outlines. Interactive point editing of entities is specified in [entities](entities.md). All commands are undoable; see [document](../document/document.md).

## Requirements

### [X] Move

Freehand: Shift+drag moves the selection in the viewport (with a ghost preview while dragging). Keyboard: Shift+arrows moves by one minor grid unit, Shift+Ctrl+arrows by one major grid unit. Move command (Ctrl+M): choose a source point, then a destination point; both snap to object points. Two source/destination points give a move including rotation in the XY plane.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Move`, `MoveByPoints`), `src/CutSense.Core/Session/EditTools.cs` (`MoveTool`), `src/CutSense.App/ViewportControl.cs` (`OnPointerPressed`, `OnPointerReleased`), `src/CutSense.App/MainWindow.Edit.cs` (`MoveSelectionByKey`)

### [ ] Three-point move

Description: While choosing source points, Ctrl+click allows up to three source points (marked red, green, blue). With one point it is a plain move. With two, the first destination is the new place of point 1 and the second destination defines a line on which point 2 will lie, so the move includes rotation in the XY plane. With three, the third destination defines a plane on which point 3 lies, giving a full 3D placement, for example aligning a mesh to a mounting plate by three bolt-hole centres.
Acceptance: Moving point A to point B puts A exactly at B; with two points, the line from moved point 1 to moved point 2 passes through the second destination; with three points, moved points 1-3 lie on the three destination-defined targets.

### [X] Resize

Command Resize (Ctrl+E) opens a dialog with one row per axis (X, Y, Z): per-axis enable checkbox, Original Size (selection extents, read-only), New Size and Percent, editing one updates the other. Preserve-aspect scales the other enabled axes by the same factor. Shortcuts: 100% (restore), mm to inches, inches to mm. Apply scales the selection about the extents lower corner (`Box3.Min`); unticked axes keep their size. Resizing changes coordinates, not the drawing unit label.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Resize`), `src/CutSense.App/EditDialogs.cs` (`Resize`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Rotate

Command Rotate (Ctrl+R): prompt for centre of rotation, then a reference-angle point; middle mouse button skips the reference and uses 0 degrees (+X). Mouse angle in the view plane, click applies; Esc cancels unchanged. With Snap to Grid active, the angle snaps only near multiples of 30 and 45 degrees. Pressing X, Y or Z selects the rotation axis; rotating 180 degrees about Y mirrors. Rotation follows the right-hand rule about the positive axis.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Rotate`, `RotationAbout`), `src/CutSense.Core/Session/EditTools.cs` (`RotateTool`), `src/CutSense.App/MainWindow.Edit.cs`

### [ ] Freehand rotation

Description: Shift with the view-rotation gesture rotates selected objects about the origin without snapping, mainly for artistic placement of 3D models.
Acceptance: Shift-rotating a selected object rotates it freely about the origin and ends with the object at the new orientation; Esc leaves entities unchanged.

### [X] Align

Command Align (Ctrl+L) opens a window with three columns, one per axis. Per axis, choose which point of the selection bounding box is aligned (for example Min, Centre, Max) or None, and enter the target coordinate. Apply moves the selection so chosen points land on entered coordinates; axes with None are untouched.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Align`), `src/CutSense.App/EditDialogs.cs` (`Align`)

### [X] Mirror

Creates a mirrored copy about a line given by two clicked points. Shift constrains the line to 0, 30, 45, 60, 90 degrees per quadrant. Originals are kept.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Mirror`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Array copy

Command Array Copy prompts for number of copies (not counting original), then offset per copy as `X,Y,Z` (Z optional, 0 assumed) with optional fourth number scale. Copy n (1-based) is offset by n times offset and scaled by `1+(scale-1)*n`. Example `0,1,0,0.9` gives copies at 90%, 80%, 70% size, each offset one more unit along Y. Original untouched.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`ArrayCopy`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Polar array copy

Command Polar Array Copy prompts for centre point, number of copies (excluding original), and angle offset per copy about X, Y, Z as `X,Y,Z` degrees (Z optional). Rotation follows right-hand rule about positive axis. Twelve evenly spaced objects use 11 copies and `0,0,30`.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`PolarArray`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Centring

Transform - Center moves selection so it is centred on drawing origin, either by Center (Extents): centre of bounding rectangle, or Center (Of Points): average of all control points.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Center`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Transform matrix editor

The ellipsis of an entity's Transform property opens an editor with the 4x4 matrix, operation drop-down (Rotate, Scale, Translate), axis choice, amount, Apply (each Apply applied in sequence, so steps combine), and Identity to reset. Positive rotations follow right-hand rule about positive axis (Z out of screen toward viewer).
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Transform`), `src/CutSense.App/EditDialogs.cs` (`MatrixEditor`), `src/CutSense.Core/Model/Entities.cs` (`Entity`)

### [X] Apply transformations

Changing Transform matrix does not change other properties; transformed values are computed when needed (drawing, measuring, toolpath generation). View - Apply Transformations bakes matrix into entity's own properties (circle centre and diameter, polyline points, ...) and resets matrix to Identity. Transforming operations either bake the matrix (`Matrix4` applied to geometry) when AutoApplyTransformations is on, or compose `m * e.Transform` when off; default is on.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`ApplyTransformations`, `Transform`), `src/CutSense.Core/Session/Workspace.cs` (`AutoApplyTransformations`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Explode

Replaces entity with its parts: polyline becomes line and arc entities; point list becomes single-point lists; text becomes one region per letter; region becomes outer and inner polylines; script entity becomes its generated entities with transform baked in. Results receive new IDs.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Explode`), `src/CutSense.Core/Model/EntityConvert.cs` (`Explode`)

### [X] Join

Command Join (Ctrl+J) joins selected entities into polylines. Prompt asks join tolerance in drawing units: endpoints closer than tolerance are joined. Result closed when chain returns to its start.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Join`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Offset

Creates polyline offset from selected shape by distance; positive offsets outside shape, negative inside. Uses Clipper2.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Offset`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Open offset

Offsetting an open polyline with Offset gives another open shape; Open Offset gives a closed shape completely enclosing source at given distance (slot or PCB track around centre line). Result may loop on itself; Break At Intersections then deleting unwanted segments cleans it.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`OpenOffset`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Boolean operations

Union (Ctrl+U): replaces selected shapes by outer boundary of their union, all selected shapes. Subtract: subtracts rest from first closed shape. Intersect: first two selected objects only. Results are polylines or regions; originals removed except Trim operands. Trim deletes parts inside or outside trimming objects; TrimAt trims one target at a clicked point (interactive Trim tool).
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Union`, `Subtract`, `Intersect`, `Trim`, `TrimAt`), `src/CutSense.Core/Session/EditTools.cs` (`TrimTool`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Fillet

Inserts arc fillets of given radius into selected shapes between adjacent straight segments only (Polyline/Rectangle, straight-straight corners). To fillet between separate lines, join them first.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Fillet`)

### [ ] Fillet on arcs and curves

Description: Extend Fillet beyond straight-straight corners to corners involving arcs or other curves.
Acceptance: Filleting a corner between a straight segment and an arc inserts a tangent arc of the given radius; straight-straight fillets behave as before.

### [X] Intersection points and break at intersections

Intersection Points adds a point list with a point at each intersection of selected shapes, as snap targets. Break At Intersections (Ctrl+B) splits selected shapes at mutual intersection points.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`IntersectionPoints`, `BreakAtIntersections`), `src/CutSense.Core/Session/Picking.cs` (`SnapPoints`)

### [X] Convert

Edit - Convert: To Region (Ctrl+I) from selected outer and inner closed shapes; To Polylines (Ctrl+P) turns circles, arcs, rectangles, splines, text outlines and lines into polylines, via `EntityConvert`. Converted entities get new IDs; MOPs still reference old ID until reassigned.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`ToPolylines`, `ToRegion`), `src/CutSense.Core/Model/EntityConvert.cs` (`ToPolylines`, `ToRegions`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Polyline edit commands

Edit - Polyline submenu, non-interactive parts: Reverse reverses point order (for open polylines switches profile offset side). Clean removes duplicate points. Break at points breaks polylines at listed points (from selected point lists). Set start point changes first control point of closed polyline (toolpath start). Arc Fit asks Arc Fit Tolerance (max deviation in drawing units) and replaces runs of small segments by single arcs where all points within tolerance; larger tolerance gives fewer segments, more deviation. Remove Overlaps removes back-tracking segments in a copy placed in active layer, keeping originals; detection removes straight spike tips only. Interactive drag-point editing is in [entities](entities.md).
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Reverse`, `Clean`, `BreakAtPoints`, `SetStartPoint`, `ArcFit`, `RemoveOverlaps`, `RemoveBacktracks`), `src/CutSense.App/MainWindow.Edit.cs`

### [ ] Automatic backtrack removal in toolpath generation

Description: Toolpath generation also removes back tracks before offsetting automatically; configuration option Offset Backtrack Check (default true) controls it. The standalone Remove Overlaps command above is delivered; automatic removal during generation is not.
Acceptance: Generating a profile toolpath from a vectorized shape with back tracks produces an offset path without back-track moves when the option is on, and with them when off.

### [X] Point list generators

Draw - Points generators create one PointListEntity each, selected after creation: Divide (closed shapes: n points, open: n+1), Step Around (points at given distances around shape), Fill (grid; even-odd rule, holes stay empty), Offset Fill (alternate rows shifted half step, row spacing step × √3/2), Centers (centre of each selected object), Extents (extremities and centre of bounding rectangle of each selected object). Requires one PointList-capable selection context; errors shown as messages.
Sources: `src/CutSense.Core/Session/PointCommands.cs` (`Divide`, `StepAround`, `Fill`, `Centers`, `Extents`), `src/CutSense.App/MainWindow.Edit.cs`

### [X] Measure and extents

Measure (key M) reports distance and delta X/Y/Z between two picked points in message window. Extremas of selection (min/max X, Y, Z, width, height) reported by command in Tools menu.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`Measure`, `Extremas`), `src/CutSense.App/MainWindow.Edit.cs`

## Constraints

- Intersect works on first two selected objects only; Subtract subtracts from first shape only.
- Fillet limited to straight-straight corners; see planned fillet extension requirement.
- Each edit command runs as one undoable change through the workspace; see [document](../document/document.md).
