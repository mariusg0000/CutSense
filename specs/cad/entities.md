# CAD entities

WHAT: Drawable entity types, their properties, mouse drawing, and derived-geometry draw commands (tangent, spirals, region fill).
HOW: Every entity is a typed object with unique ID assigned by drawing, Tag and 4x4 Transform; entities live in layers. Toolpath generation converts any entity to polylines internally because polylines map directly to feed and arc moves. Edit commands: [editing](editing.md). Meshes and bitmaps: [surface-bitmap](surface-bitmap.md). Script entities: [scripting](scripting.md).

## Scope

Entity data and draw gestures for polyline, line, circle, arc, rectangle, point list, text, region, spline, ellipse. Common prompt/snapping mechanics: [viewport](../ui/viewport.md), [workspace](../ui/workspace.md). Surfaces, bitmaps and script objects are specified in their primary documents and listed here only as entity types.

## Requirements

### [X] Common entity properties

Every entity has: Tag (general-purpose multi-line text); Transform (4x4 matrix applied when drawn, measured and used as source; identity = none; shown as 4x4 editor, edited via [editing](editing.md#x-transform-matrix-editor)); Visible (display-only, see Groups and visibility); GroupId (0 = none, see Groups and visibility); read-only ID, layer and type. Entities hold unit-less data in drawing coordinates before Transform; extents apply Transform to sampled outline points.
Sources: `src/CutSense.Core/Model/Entities.cs` (`Entity`)

### [X] Entity groups and visibility

`Drawing.Groups` holds `EntityGroup` entries; membership is `Entity.GroupId` on the entity, one group per entity, one level only (no nesting). Group command requires at least 2 selected entities; Ungroup clears membership; Expand selects group members. Shortcuts: Group Ctrl+Shift+G, Ungroup Ctrl+Alt+G; Space toggles visibility only with view focused. `Visible=false`: entity not drawn, picked, printed or exported, but still machined — toolpaths and gcode unchanged. MOPs reference group ids (`GroupIds`) resolved at generation in `SourceShapes`, so adding an entity to a group updates the toolpath without editing the MOP.
Rationale: Membership on entity avoids member lists to keep in sync; undo and replacement keep working; nesting out of scope for simplicity. Visibility display-only so hiding never silently changes gcode. Group shortcuts avoid Ctrl+G (Snap to Grid).
Sources: `src/CutSense.Core/Model/Entities.cs` (`Entity`), `src/CutSense.Core/Model/EntityGroup.cs` (`EntityGroup`), `src/CutSense.Core/Session/GroupCommands.cs` (`GroupCommands`)

### [X] Polyline

Sequence of points with X, Y, Z and Bulge (tan(sweep/4); 0 = straight; positive = counter-clockwise), forming straight and circular-arc segments. Closed flag must be set explicitly; coincident first/last points do not auto-close. Open polylines have no inside/outside; closed have defined inside/outside. Differing Z yields 3D polyline; 2D operations use X/Y unless stated. Draw: click places points; Enter/middle-click finishes open; click first point or C closes; Esc cancels; typed coordinates accepted.
Sources: `src/CutSense.Core/Model/Entities.cs` (`PolylineEntity`), `src/CutSense.Core/Geometry/Polyline.cs` (`Polyline`), `src/CutSense.Core/Session/DrawTools.cs` (`PolylineTool`)

### [X] Line

Like polyline but straight segments only, multiple points, no bulge. Drawn like polyline. Accepted as operation source like open polyline. Converting to polyline preserves points.
Sources: `src/CutSense.Core/Model/Entities.cs` (`LineEntity`), `src/CutSense.Core/Session/DrawTools.cs` (`LineTool`), `src/CutSense.Core/Model/EntityConvert.cs` (`ToPolylines`)

### [X] Circle

Properties: Center, Diameter, Tag, Transform. Draw: click centre, move to define radius, click to finish.
Sources: `src/CutSense.Core/Model/Entities.cs` (`CircleEntity`), `src/CutSense.Core/Session/DrawTools.cs` (`CircleTool`)

### [X] Arc

Properties: Center, Radius, Start (angle of first point, degrees, 0 along +X), Sweep (angle to second point, positive counter-clockwise, negative clockwise), Tag, Transform. Draw: click two endpoints, then click to place centre; Shift inverts arc direction while moving centre.
Sources: `src/CutSense.Core/Model/Entities.cs` (`ArcEntity`), `src/CutSense.Core/Geometry/Arc.cs` (`Arc`), `src/CutSense.Core/Session/DrawTools.cs` (`ArcTool`)

### [X] Rectangle

Properties: LowerLeft, Width, Height, CornerRadius, Tag, Transform. Draw: click one corner, move to define diagonal, click to finish. CornerRadius 0 gives four straight segments; positive gives four arcs (radius clamped to half min(Width, Height)). Converting to polyline gives new ID with arc segments for rounded corners.
Sources: `src/CutSense.Core/Model/Entities.cs` (`RectangleEntity`), `src/CutSense.Core/Session/DrawTools.cs` (`RectangleTool`)

### [X] Point list

Set of points, mainly drill positions. Properties: Points (X, Y, Z collection), Tag, Transform, edited as semicolon-separated text in property grid. Draw: each click adds point; Enter/middle-click finishes. Explode splits multi-point list into single-point lists. Generators that create point lists from geometry are in [editing](editing.md#x-point-list-generators).
Sources: `src/CutSense.Core/Model/Entities.cs` (`PointListEntity`), `src/CutSense.Core/Session/DrawTools.cs` (`PointListTool`), `src/CutSense.Core/Session/PropertyRows.cs`

### [X] Text

Text converted to outline polylines (arcs where font allows) when used as source or exploded. Properties: Text (ellipsis opens multi-line editor), Font, Regular/Bold/Italic, Height (em-based; scale Height/1000; exact dimensions via resizing converted outline), CharSpace (default 1; scales character spacing only), LineSpace (default 1), Location, HorizontalAlignment (Left/Center/Right), VerticalAlignment (Top/Center/Bottom; Bottom = baseline), Tag, Transform. Draw: Text command asks location (click), opens text dialog, repeats until cancelled; double-click reopens dialog — the only entity with double-click edit.
Rationale: SkiaSharp used for glyph outlines: MIT licensed, finds system fonts, already Avalonia dependency, so no new package.
Sources: `src/CutSense.Core/Model/Entities.cs` (`TextEntity`), `src/CutSense.Core/Model/TextOutline.cs` (`TextOutline`), `src/CutSense.Core/Session/DrawTools.cs` (`TextTool`), `src/CutSense.App/MainWindow.Commands.cs`

### [ ] Text glyph fallback

Description: a character (code point, not a control character) whose glyph is missing from the text's typeface takes its outline and advance from a system font that has it (font manager character match for the same family and style); line metrics stay those of the text's typeface, and advances, Char Space and alignment include the fallback glyphs. When no system font has the character, the missing-glyph shape is drawn as before. Text without missing glyphs is unchanged.
Acceptance: text without missing glyphs gives the same outlines as before; a character missing from the default typeface but matched by a system font gives the same outline as the same text with Font set to that font; with no match the outline is unchanged; centered text with a fallback character is centered over its full advance.
Rationale: a character absent from the font (seen with U+2212 minus) was drawn and engraved as a box, visible only by looking at the drawing.

### [X] Region

Closed outer shape with any number of closed inner holes. Created from selection of outer/inner closed shapes via Convert To Region ([editing](editing.md#x-convert)). Accepted as source by Pocket, Profile, Engrave. Explodes back to outer/inner polylines; output of boolean commands.
Sources: `src/CutSense.Core/Model/Entities.cs` (`RegionEntity`), `src/CutSense.Core/Model/EntityConvert.cs` (`ToRegions`), `src/CutSense.Core/Session/EditCommands.cs` (`ToRegion`)

### [X] Spline

NURBS curve: ControlPoints, Weights, Degree (default 3), Knots (empty = clamped uniform). Draw: clicks place control points; Enter/middle-click finishes; Esc cancels. As operation source approximated by polyline flattening within tolerance; Convert To Polyline makes it permanent. Property grid shows Degree + ControlPoints as text; no weights row.
Sources: `src/CutSense.Core/Model/Entities.cs` (`SplineEntity`), `src/CutSense.Core/Geometry/Nurbs.cs` (`Nurbs`), `src/CutSense.Core/Session/DrawTools.cs` (`SplineTool`), `src/CutSense.Core/Session/PropertyRows.cs`

### [X] Ellipse

Draw - More - Ellipse: draw bounding rectangle with mouse. Result is closed polyline with 72 vertices, no ellipse parameters afterwards, touches rectangle side midpoints.
Sources: `src/CutSense.Core/Session/DrawTools.cs` (`EllipseTool`), `src/CutSense.Core/Model/Entities.cs` (`PolylineEntity`)

### [X] Surface entity

Triangle mesh entity (Vertices, Faces as index triples), common Tag/Transform. Full specification in [surface-bitmap](surface-bitmap.md#x-surface-entity).
Sources: `src/CutSense.Core/Model/Entities.cs` (`SurfaceEntity`)

### [X] Script object

Entity type holding script text and generated entities; common Tag/Transform. Full specification in [scripting](scripting.md#x-script-entity).
Sources: `src/CutSense.Core/Model/Entities.cs` (`ScriptEntity`)

### [X] Bitmap object

Linked-image entity exposing traced vectors as live geometry. Full specification in [surface-bitmap](surface-bitmap.md#x-bitmap-entity).
Sources: `src/CutSense.Core/Model/BitmapEntity.cs` (`BitmapEntity`)

### [ ] Interactive point editing

Description: Double-click (or Edit command) shows control points as draggable markers for polyline, line, circle (centre + circumference), arc (centre/start/end), rectangle (drag corner, stays rectangular), point list (drag markers, click empty to add) and spline (control points + curvature handles; Ctrl while dragging a control point temporarily breaks its handle link). Enter/middle-click accepts, Esc cancels. Collection editors: polyline points/bulge table and point-list table with typed X/Y/Z, row delete, `*` add row, tab-delimited cut/copy/paste. Currently only Text double-click reopening its dialog is delivered; other entities expose points as property-grid text only, and polyline points/bulge are not in the grid at all.
Acceptance: Dragging a polyline point moves only that point and adjacent segment ends; pasting two tab-separated lines into point-list editor adds two points; Ctrl-dragging a spline control point does not move its handles; Esc cancels edits.

### [ ] Tangent line

Description: Draw - More - Tangent. Move over a first circle, arc, or arc segment of a polyline; line end follows and sticks to curve, click fixes it (point slides along curve per line orientation). Moving over second curve shows triangle marker at nearest tangent point; click on marker finishes line. Grid snapping may be switched off to feel attraction.
Acceptance: Between two circles, new line is tangent to both at picked ends.

### [ ] Flat spiral

Description: Draw - More - Flat Spiral. Dialog asks Stepover (distance between turns) and Direction (CW/CCW). Click centre, then point for outer radius as for circle. Result is polyline of arcs.
Acceptance: With stepover 2, adjacent turns are 2 units apart along a radius.

### [ ] Spiral path

Description: Draw - More - Spiral Path. For selected shape (path), dialog asks Stepover, Direction and spiral Radius; spiral-shaped curve running along path created. Used with Engrave operation for material removal with less tool load.
Acceptance: Spiral follows straight-line path as train of loops of given radius.

### [ ] Trochoidal path

Description: Draw - More - Trochoidal Path. Same inputs as Spiral Path, but result is series of arcs travelling along path rather than continuous spiral. With Engrave operation gives quick slotting with low tool load.
Acceptance: Generated path advances by stepover each arc and stays within radius of selected path.

### [ ] Region fill patterns

Description: Draw - Fill Region fills closed shapes, regions or polylines with line pattern. Parameters: Margin (distance from source shapes where fill lines stop; tool radius in pocketing) and Step Over (distance between fill lines). Patterns: Inside Offsets, Outside Offsets, Inside + Outside Offsets, Horizontal Hatch, Vertical Hatch. Same generator used by Pocket and 3D waterline roughing; see [operations-2d](../cam/operations-2d.md).
Acceptance: Outside-offset fill of square with margin 1 and step 2 yields concentric squares 1, 3, 5 ... units from edge.

## Constraints

- Polyline coincident first/last points do not imply Closed; Closed flag must be set, otherwise results undefined.
- Text lettering engraved with Pocket should be converted to polylines/regions first only when font is not outline-based.
