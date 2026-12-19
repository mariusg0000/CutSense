# Product overview

WHAT: Defines CutSense's purpose, scope, delivery phases, global conventions, and glossary. All other specifications refine this one.
HOW: CutSense is an independent CAD/CAM product, specified in its own wording. Each requirement in the other specifications carries a phase tag (P1, P2, P3).

## Scope

In scope: a desktop-class CAD/CAM program that creates or imports 2D and 3D geometry, defines machining operations on it, previews toolpaths in a 3D view, and writes gcode through a user-configurable post processor.
Out of scope: machine control or gcode sending, material removal simulation as a core feature (an external simulator may be launched; a built-in simulator view is specified with the CAM simulator), CAD solid modelling beyond simple extrusion and fill, cutter radius compensation codes (G41/G42 are only output on request through post processor macros), tool-change automation beyond emitting codes, cloud features.

## Requirements

### [ ] Phase tagging and phase independence

Description: Every requirement in the other specifications names exactly one phase; a phase can be delivered and used without the later phases. The product scope is large; the phases let the 2D core be usable (drawing to gcode) before the heavier 3D and extension features.
Acceptance: no requirement in the sibling specifications is untagged or double-tagged, and P1 alone supports drawing to gcode.

## Constraints

Durable global conventions. No delivery status applies to this section.

- Product name is CutSense. Its native document is a CutSense-owned, versioned, human-readable file (see [document](../document/document.md)).
- Property and command names follow common CNC vocabulary (for example Depth Increment, Target Depth, Clearance Plane); UI layout and texts are original.
- Right-handed coordinate system; drawing plane XY; +Z points toward the viewer in the default XY view and away from the stock (up); negative Z is into the stock.
- Angles in degrees; 0 degrees along +X; positive angles counter-clockwise (right-hand rule about the axis).
- Arc segments in polylines use a bulge value equal to tan(sweep/4); 0 is a straight segment, sign gives direction.
- Z of a machining depth is a coordinate, not a distance: Target Depth is the Z of the finished bottom; Stock Surface is the Z where cutting starts. A Target Depth above the Stock Surface is clamped to the Stock Surface with a warning.
- The documented tool path is the path of the cutter tip centre (tool centre, not the cut edge).
- Units: each drawing is millimetres or inches (see [document](../document/document.md)). Changing the unit label never rescales geometry; scaling is a separate resize command.
- All generated gcode is deterministic for identical input, settings, and post processor; regenerating the same drawing twice yields byte-identical gcode apart from date macros.
- Responsive UI during long operations: toolpath generation (phase P1) and bitmap vectorization with small smoothing (P2) run off the UI thread, are cancellable, and report progress in the message window. The number of worker threads is configurable.
- Operating systems: Windows and Linux at minimum; macOS not excluded. The choice is recorded in [architecture](../platform/architecture.md).
- Delivery phases: P1 (core 2D/2.5D): document model, layers, 2D entities (polyline, circle, arc, line, rectangle, text, point list, region), CAD editing and transformations, Profile, Pocket, Drill, Engrave, V-Carve operations, lead moves, holding tabs, CAM styles/presets, tool libraries, post processor, gcode output and editing, DXF import/export, 3D view with toolpath display, configuration, undo/redo.
- Delivery phases: P2 (3D and imagery): surfaces and meshes (STL, 3DS, RAW), 3D Profile operation (waterline, scanline, back face, mold, boundaries), surface editing (plane slice, silhouette, project lines), bitmap objects, image to heightmap, STEP and Gerber import, side profiles, region-fill patterns exposed as a drawing command, trochoidal and spiral path drawing, speeds and feeds calculator, printing.
- Delivery phases: P3 (extended): Lathe operation, scripting entity and plugin API, nesting, rotary (4th axis) wrapping, NC File back-plotting, toolpath-to-geometry and toolpath-to-DXF export, translations, external simulator hook.
- Resolved reference inconsistency: region conversion shortcut is Ctrl+I (not Ctrl+R); Ctrl+R rotates.
- Resolved reference inconsistency: focus toggle for selected entities is Ctrl+Tab (not Alt+Tab).
- Resolved reference inconsistency: the speeds and feeds example feed rate is mm/min (not m/min).
- Resolved reference inconsistency: CutSense displays rapids between MOPs and from/to the clearance plane.
- Resolved reference inconsistency: the Absolute arc-centre post processor section outputs the absolute-arc-centre code (typically G90.1); the Incremental section outputs the incremental code (typically G91.1).
- Resolved reference inconsistency: Roughing Clearance applies to Profile, Pocket, 3D Profile, and Lathe; Roughing/Finishing applies only to 3D Profile and Lathe.
- Resolved reference inconsistency: the MOP Transform property is omitted from P1 and included in P3 as an experimental toolpath transform.

## Glossary

- MOP: machining operation, an object that generates toolpaths from entities.
- Part: group of MOPs inside Machining with optional stock, tools, style library, nesting, and origin.
- Machining: top-level folder holding Parts and drawing-wide gcode settings.
- Entity / primitive: drawing object with a unique numeric ID.
- Style (CAM Style): reusable set of default MOP parameters.
- Post processor: template set that converts toolpath moves into controller-specific gcode.
- Toolpath: ordered moves (rapids, feeds, arcs) of the tool centre.
- Stock: block of material from which the part is cut.
- Tab / bridge: uncut material left to hold parts.
- Heightmap: 3D line or mesh derived from image brightness.
