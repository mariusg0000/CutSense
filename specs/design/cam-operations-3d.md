# CAM operations: 3D Profile

WHAT: Defines the 3D Profile operation that machines triangle-mesh surfaces with waterline and scanline methods, roughing and finishing, front and back faces, molds, boundaries, and the experimental additive mode.
HOW: The MOP slices or scans the selected surfaces ([cad-surface-bitmap.md](cad-surface-bitmap.md)) against a tool model (end mill, bull nose, ball nose) and outputs toolpaths. It shares the common model of [cam-operations-common.md](cam-operations-common.md) and the pocket fill generator of [cad-entities.md](cad-entities.md). Generation is long-running and runs off the UI thread.

## Scope

All P2. Replaces the older "bas relief" method of the reference product. Excludes automatic 3D holding tabs (not offered by the reference; a manual method is described below).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P2 scope marked [X] or [~]): [cam-3d-profile.md](../implemented/cam-3d-profile.md).

## Requirements

### [X] Sources and supported features

**Description:** (P2) Sources are surface entities (STL, 3DS, RAW files, extrusions, bitmap surfaces). Features: waterline roughing and finishing, horizontal and vertical Z scanline roughing and finishing, front face and back face machining, molds from positive shapes, restriction of the machining area, experimental additive toolpaths. Shared properties not repeated here (Name, Enabled, Primitive IDs, Style, Tag, Start Point, Clearance Plane, Stock Surface, Target Depth, Work Plane, feeds, spindle, tool, Custom MOP Header/Footer, Transform, Optimisation Mode, Velocity Mode, Depth Increment, Cut Ordering, Max Crossover Distance, Milling Direction, Lead In Move, Lead Out Move, Roughing / Finishing, Roughing Clearance, StepOver, Stepover Feedrate, Region Fill Style) apply with the meanings below.

**Acceptance:** a 3D Profile on an STL gives a toolpath for each method in the following requirements.

### [X] Profile 3D Method

**Description:** (P2) **Profile 3D Method** selects the strategy:
- **Waterline Rough:** a series of horizontal slices of the model at each Depth Increment, each slice pocketed (using Region Fill Style) up to the boundary shape. Tool profile does not influence the toolpath.
- **Waterline Finish:** one offset profile (tool-offset contour) per slice. The tool profile is respected for ball and bull nose cutters. StepOver is not used.
- **Horizontal** and **Vertical:** Z scanline: the tool is moved along lines parallel to X (horizontal) or Y (vertical); the model height is tested along each line. StepOver is the distance between scan lines; **Resolution** is the distance along a line between height tests, as a fraction 0 to 1 of the tool diameter (larger is faster but may overcut small features). **Start Corner** selects the corner where scanning starts. Tool profile is respected (ball and bull nose).
- **Region Fill Style** applies to Waterline Rough only.
- **StepOver** is: for scanlines, the scan line spacing; for waterline roughing the offset spacing; unused for waterline finish.
- **Roughing / Finishing:** for scanlines, Roughing computes toolpaths at each Depth Increment; Finishing computes only the final Target Depth path. A Depth Increment of 0 gives a single finishing pass.
- **Roughing Clearance:** stock left after the cut (for example 1 mm after roughing so waterline marks vanish in the finish).
- Typical workflow: waterline rough with a large flat end mill, then horizontal and/or vertical scanline finish with a ball or bull nose (a vertical pass after a horizontal pass gives a finer finish).

**Acceptance:** Waterline Rough with Depth Increment 3 creates layers every 3 units; Horizontal with StepOver 0.1 and a 3 mm tool gives scan lines 0.3 mm apart; Finishing with Depth Increment 0 gives a single pass.

### [X] Scanline gradient threshold

**Description:** (P2) **Scanline Gradient Threshold** (degrees, 90 is vertical) suppresses scanline segments steeper than the threshold. Use a scanline finish with a reduced threshold together with a waterline finish: waterline suits steep areas, scanlines suit shallow areas. A Boundary Margin of minus the tool radius keeps scanlines inside shallow areas.

**Acceptance:** with threshold 45, no scanline segment has a slope above 45 degrees.

### [ ] Plane slice only and arc fitting

**Description:** (P2)
- **Plane Slice Only:** the waterline routines work best with natural curved shapes; engineered shapes with perpendicular sides may fail. True uses simple plane slices instead; works only with shapes without overhangs.
- **Auto Arc Fitting:** true applies arc fitting to the toolpath, producing smoother and faster-to-calculate paths at possible small inaccuracy. **Arc Fit Tolerance:** deviation limit for it; 0 chooses an automatic value.
- **Back Face Culling:** true ignores faces pointing away from the front for speed; false disables it, needed when triangle winding is inconsistent.

**Acceptance:** with Back Face Culling false, a mesh with inconsistent winding still machines completely.

### [~] Boundary

**Description:** (P2) By default the machined area is the minimum around the objects. Properties:
- **Boundary Method:** **Shape Outline** (outline of the source models), **Bounding Box** (rectangle enclosing the geometry), **Selected Shapes** (2D or 3D shapes listed in **Boundary Shape IDs**; ellipsis picks them).
- **Boundary Margin:** extends the boundary by this distance; greater than 0 is recommended for waterline with Shape Outline.
- **Boundary Taper:** angle in degrees from vertical for the outer boundary edge to give cutter clearance at depth.
- **Clip Area Min** and **Clip Area Max:** 2D points defining a rectangle outside which nothing is machined; both zero means no clipping.

**Acceptance:** Bounding Box with Margin 2 machines a rectangle 2 units larger on each side than the model extents; Clip Area limits toolpaths to the rectangle.

### [X] Back face machining

**Description:** (P2) The model is flipped to cut the reverse side, from the same stock turned over or from separate stock later joined. Properties:
- **Back Face:** true generates the back face toolpath; a valid Back Face Zero Z is required.
- **Back Face Zero Z:** the current Z coordinate that becomes Z=0 after the model is flipped. If machine Z=0 is the table, use 0 (the model rotates about Z=0 and a positive Stock Surface is used). If Z=0 is the top of the stock, use the deepest Z of the model.
- **Flip Axis:** the axis (X or Y) about which the stock is turned.
- The back toolpaths are displayed in the orientation in which they will be machined, possibly overlaying the front face; hiding the surface layer or wireframe view makes them readable.
- A Part holding front roughing and finishing can be copied to create the back face Part.

**Acceptance:** with Flip Axis X and Back Face Zero Z 0, the generated Z values are mirrored about Z=0 relative to the front toolpath.

### [~] Manual 3D holding tabs

**Description:** (P2) No automatic 3D tabs. Documented method: draw a circle at the origin with the tab diameter; extrude it (Draw - Surface - Extrude) to a length spanning the model plus tool margin, with an Arc Expand Tolerance; centre and rotate the cylinders to places around the model; add them to the MOP's sources by Select Drawing Objects; set **Boundary Method = Selected Shapes** and **Boundary Shape IDs** to the main surface only so the toolpath does not machine around the cylinder ends.

**Acceptance:** the generated toolpath leaves the cylinders uncut and does not machine around their ends.

### [X] Mold

**Description:** (P2) **Mold** true generates a negative mold toolpath from a positive shape.

**Acceptance:** machining a hemisphere with Mold gives a hemispherical cavity.

### [~] Additive mode

**Description:** (P3, experimental) **Additive** true generates a toolpath for extrusion heads: from lowest to highest Z levels, the lowest level starting at Z = Stock Surface; best with Waterline Rough and a small Depth Increment. Extruder control needs post processor support not defined in P3.

**Acceptance:** generated levels go from low to high Z; no tool-compensation or spindle codes are produced for this mode.

### [ ] Related drawing-level settings

**Description:** (P2) Settings in Machining options ([gcode-output.md](gcode-output.md)) especially useful for 3D: **Rebuild Toolpath Before Post** (Prompt option avoids regenerating long toolpaths unnecessarily), **Fast Plunge Height** (rapid down to this distance above the last cut depth; a value slightly larger than Depth Increment is safest) and **Toolpath Visibility = Selected Only** (document-model).

**Acceptance:** with Rebuild Toolpath Before Post = Prompt, creating gcode asks whether to regenerate; answering No uses the last generated toolpaths.

### [ ] Positioning models

**Description:** (P2) Loading by File - Open or dragging a file into the window; if the model is not visible (too small versus the stock block), hide the stock (View - Show stock) and use Zoom To Fit. The model must face +Z toward the viewer; Resize, Rotate and Align ([cad-editing.md](cad-editing.md)) position it. A recommended alignment for Z=0 at the stock top: X Left 0, Y Bottom 0, Z Upper at a small negative value (for example -0.5); for Z=0 at the work table: Z Centre 0.

**Acceptance:** Align with those values puts the model's lower-left at the origin and its top just below the stock surface.

## Open Questions

- Extruder control for Additive is undefined in the reference; kept experimental and out of P2.
