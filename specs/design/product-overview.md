# Product overview

WHAT: Defines CutSense's purpose, scope, delivery phases, global conventions, and glossary. All other design documents refine this one.
HOW: CutSense is an independent CAD/CAM product, specified in its own wording. Each requirement carries a phase tag (P1, P2, P3) in its Description.

## Scope

In scope: a desktop-class CAD/CAM program that creates or imports 2D and 3D geometry, defines machining operations on it, previews toolpaths in a 3D view, and writes gcode through a user-configurable post processor.

Out of scope: machine control or gcode sending, material removal simulation (an external simulator may be launched), CAD solid modelling beyond simple extrusion and fill, cutter radius compensation codes (G41/G42 are only output on request through post processor macros), tool-change automation beyond emitting codes, cloud features.

Approval (document scope): specification approved by the user on 2026-10-07; implementation is not approved. Progress for every requirement is `[ ]` until implementation is approved and verified.

## Requirements

### [ ] Delivery phases

**Description:**
- **P1 (core 2D/2.5D):** document model, layers, 2D entities (polyline, circle, arc, line, rectangle, text, point list, region), CAD editing and transformations, Profile, Pocket, Drill, Engrave, V-Carve operations (see [cam-operations-vcarve.md](cam-operations-vcarve.md)), lead moves, holding tabs, CAM styles, tool libraries, post processor, gcode output and editing, DXF import/export, 3D view with toolpath display, configuration, undo/redo.
- **P2 (3D and imagery):** surfaces and meshes (STL, 3DS, RAW), 3D Profile operation (waterline, scanline, back face, mold, boundaries), surface editing (plane slice, silhouette, project lines), bitmap objects, image to heightmap, STEP and Gerber import, side profiles, region-fill patterns exposed as a drawing command, trochoidal and spiral path drawing, speeds and feeds calculator, printing.
- **P3 (extended):** Lathe operation, scripting entity and plugin API, nesting, rotary (4th axis) wrapping, NC File back-plotting, toolpath-to-geometry and toolpath-to-DXF export, translations, external simulator hook.

**Acceptance:** every requirement in the other design documents names exactly one phase; a phase can be delivered and used without the later phases.

**Rationale:** the reference product is large; the phases let the 2D core be usable (drawing to gcode) before the heavier 3D and extension features.

### [ ] Naming, file format, and originality

**Description:** The product name is CutSense. Its native document is a CutSense-owned, versioned, human-readable file (see [document-model.md](document-model.md)); it does not read or write the reference product's `.cb` files. Property and command names follow common CNC vocabulary (for example Depth Increment, Target Depth, Clearance Plane); UI layout and texts are original.

**Acceptance:** an opened CutSense file never claims to be, or is saved as, the reference format; reviewing the shipped UI strings and help finds no copied reference text.

**Rationale:** the reference product is commercial; the user chose a functionally equivalent design of our own.

### [ ] Global geometric conventions

**Description:**
- Right-handed coordinate system; the drawing plane is XY; +Z points toward the viewer when looking at the default XY view and away from the stock (up). Negative Z is into the stock.
- Angles in degrees; 0 degrees along +X; positive angles are counter-clockwise (right-hand rule about the axis).
- Arc segments in polylines use a bulge value equal to tan(sweep/4); 0 is a straight segment, sign gives direction.
- Z of a machining depth is a coordinate, not a distance: Target Depth is the Z of the finished bottom. Stock Surface is the Z where cutting starts. A Target Depth above the Stock Surface is clamped to the Stock Surface with a warning.
- The documented tool path is the path of the cutter tip centre (tool centre, not the cut edge).

**Acceptance:** the acceptance scenarios in [acceptance-scenarios.md](acceptance-scenarios.md) give the stated depths, directions, and angles.

### [ ] Units

**Description:** Each drawing has a unit system, millimetres or inches (see [document-model.md](document-model.md)). Changing the unit label never rescales geometry; scaling is a separate resize command.

**Acceptance:** switching units leaves all coordinates numerically unchanged and relabels dimensions, grids, and defaults.

### [ ] Non-functional expectations

**Description:**
- Responsive UI during long operations: toolpath generation (notably 3D waterline, scanline) and bitmap vectorization with small smoothing run off the UI thread, are cancellable, and report progress in the message window. (Reference product blocks the UI; this is an improvement.) Phase P1 for toolpath generation, P2 for others.
- Number of worker threads is configurable.
- Operating systems: Windows and Linux at minimum (mac-OS not excluded); the choice is recorded in [platform-architecture.md](platform-architecture.md).
- All generated gcode is deterministic for identical input, settings, and post processor.

**Acceptance:** regenerating the same drawing twice yields byte-identical gcode (apart from date macros).

## Glossary

- **MOP:** machining operation, an object that generates toolpaths from entities.
- **Part:** group of MOPs inside Machining with optional stock, tools, style library, nesting, and origin.
- **Machining:** top-level folder holding Parts and drawing-wide gcode settings.
- **Entity / primitive:** drawing object with a unique numeric ID.
- **Style (CAM Style):** reusable set of default MOP parameters.
- **Post processor:** template set that converts toolpath moves into controller-specific gcode.
- **Toolpath:** ordered moves (rapids, feeds, arcs) of the tool centre.
- **Stock:** block of material from which the part is cut.
- **Tab / bridge:** uncut material left to hold parts.
- **Heightmap:** 3D line or mesh derived from image brightness.

## Open Questions

Inconsistencies found in the reference documentation. Each is resolved by the chosen behaviour unless the user overrides.

- Region conversion shortcut is Ctrl+I in the shortcut table but Ctrl+R on the entities page, and Ctrl+R is also Rotate. Chosen: Ctrl+I converts to Region, Ctrl+R rotates.
- Focus toggle for selected entities is ALT+TAB in the configuration page and CTRL+TAB in the change log. Chosen: Ctrl+Tab (Alt+Tab is normally taken by the operating system).
- The speeds and feeds example shows a feed rate of 238.74 "m/min"; the formula gives mm/min. Chosen: mm/min.
- The reference notes that rapids between MOPs are not displayed. Chosen: CutSense displays rapids between MOPs and from/to the clearance plane.
- The two arc-centre post processor sections both say "Absolute" in their description. Chosen: the Absolute section outputs the absolute-arc-centre code (typically G90.1) and the Incremental section the incremental code (typically G91.1).
- Roughing/Finishing and Roughing Clearance are listed on all MOP types but are stated to work only for 3D Profile and Lathe in one place, while Roughing Clearance also affects Profile and Pocket (tutorials). Chosen: Roughing Clearance applies to Profile, Pocket, 3D Profile, and Lathe; Roughing/Finishing only to 3D Profile and Lathe.
- The Transform property of MOPs is called experimental. Chosen: omit from P1; include in P3 as an experimental toolpath transform.
