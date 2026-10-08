# CAM operations: Lathe

WHAT: Defines the turning (lathe) operation: how profile lines are drawn, the lathe-specific properties, stock and origin conventions, and the post processor and tool-library settings it needs.
HOW: The user draws a profile line in the XY plane laid out as seen from the front of a lathe (turning X axis drawn along -Y, turning Z axis drawn along +X). The MOP machines in the XZ work plane using radius-based parameters, and the post processor converts coordinates to lathe X (radius or diameter) and Z. Common MOP model: [cam-operations-common.md](cam-operations-common.md); post processor: [gcode-postprocessor.md](gcode-postprocessor.md).

## Scope

All P3, delivered as a built-in feature that may use the plugin mechanism ([cad-scripting.md](cad-scripting.md)). Only profile turning (roughing and finishing). Out of scope: facing, boring, threading, a full lathe tool shape (only the tool nose radius). Lathe gcode must be simulated or air-cut before use; this is stated in the manual and in the operation's help text.

Approval (document scope): specification approved 2026-10-07; implementation approved by the user (continue until complete); delivered in [implemented/cam-operations-lathe.md](../implemented/cam-operations-lathe.md); remaining gaps are listed there.

## Requirements

### [X] Drawing a lathe profile

**Description:** (P3)
- Draw only the line to be cut, as an open polyline or line. Do not draw closed shapes, a mirrored copy about the turning axis, or lines along the turning axis; they would be cut.
- Lathe +X is drawn in the -Y direction; lathe +Z is drawn in the +X direction.
- The profile may be drawn anywhere; if it is away from the origin, set the Machining Origin ([cam-operations-common.md](cam-operations-common.md)) to a point on the axis of rotation at lathe Z=0, through the Part or Machining Machining Origin property (draggable red X).
- The part is drawn to allow for tool size and shape because only the nose radius is modelled.
- Toolpaths are converted to lathe X and Z when gcode is produced.

**Acceptance:** a profile line drawn along +X at Y=-5 produces lathe moves with Z increasing along the profile and X=5 (radius).

### [X] Menu entry and required settings

**Description:** (P3) Machining - Lathe inserts the operation for the selected profile line; there is no toolbar or context menu button. The operation expects: Work Plane XZ; Stock Surface equal to the stock radius; Clearance Plane greater than the stock radius; Machining Origin on the rotation axis; Tool Diameter equal to twice the tool nose radius; Tool Profile Lathe; Roughing / Finishing chosen; a small Roughing Clearance when roughing; suitable Depth Increment and feedrates; the stock object if needed; and a lathe post processor (Mach3-Turn, Mach3-Turn-CV, EMC2-Turn shipped as samples). The MOP warns when Work Plane is not XZ.

**Acceptance:** inserting the operation sets Work Plane XZ and Tool Profile Lathe by default (style defaults); a warning appears for a non-XZ work plane.

### [X] Lathe properties

**Description:** (P3) Properties and meaning:
- **Clearance Plane:** the safe X lathe coordinate to avoid stock, always expressed as a radius.
- **Stock Surface:** X offset (radius) of the stock surface at which to start machining; explicit or derived from the stock object; always a radius.
- **Depth Increment:** radial X distance between parallel cuts when roughing.
- **Lathe Cut Direction:** **Right Hand** (cuts move from +Z toward -Z) or **Left Hand** (from -Z toward +Z).
- **Lathe Lead In Length:** length of the 45 degree lead in moves; 0 disables.
- **Lathe Lead Out Length:** length of the 45 degree back away moves; 0 disables.
- **Roughing / Finishing:** Roughing makes straight passes at each Depth Increment down to the source shape plus Roughing Clearance, followed by a single cut following the shape at the clearance distance. Finishing makes only the single following cut at the Roughing Clearance distance.
- **Roughing Clearance:** stock left (negative values oversize).
- **Tool Profile:** the Lathe tool profile should always be used; the post processor derives the tool radius from the tool diameter.
- **Work Plane:** always XZ.
- Shared: Name, Enabled, Primitive IDs, Style, Tag, Start Point, Cut Feedrate, Plunge Feedrate, Max Crossover Distance, Optimisation Mode, Spindle Direction, Spindle Speed, Spindle Range, Tool Number, Tool Diameter, Velocity Mode, Custom MOP Header, Custom MOP Footer.

**Acceptance:** Roughing with Depth Increment 1 on stock radius 5 and profile radius 2, clearance 0.2: passes at X=4, 3, then a following cut at X profile+0.2; Right Hand direction moves toward decreasing Z.

### [X] Stock for lathe

**Description:** (P3) Stock is defined as a rectangular block (cylindrical stock is not supported; it shows as a block). With Stock Surface Auto: the stock X size is the length along the lathe Z axis; its Y and Z sizes are both the diameter; Stock Surface is the radius; the Stock Offset Y is minus the radius. Example: 9 mm diameter and 100 mm long stock.

**Acceptance:** Stock Surface Auto resolves to half the stock Y size.

### [~] Lathe post processor properties

**Description:** (P3) Post processor properties relevant to the lathe ([gcode-postprocessor.md](gcode-postprocessor.md)):
- **Clearance Plane Axis:** axis of clearance moves; Z for milling, must be X for turning.
- **Lathe X Mode:** X coordinates written as Radius or Diameter; MOP parameters (Depth Increment, Stock Surface, Clearance Plane) are always radii regardless.
- **Lathe Tool Radius Offset:** false outputs the toolpath at the tool radius centre; true outputs the virtual tool point: X offset by minus tool radius, and Z offset by minus tool radius for right hand cuts or plus tool radius for left hand cuts.
- **X Mode Diameter** and **X Mode Radius:** codes selecting diameter or radius mode (for example G7 and G8 in LinuxCNC).
- **Invert Arcs:** CW arcs written as CCW and vice versa (useful for front face operations).
- **Arc Output:** **Normal** (G2, G3) or **Convert To Lines** (last resort; uses Arc To Lines Tolerance, smaller means smoother and larger files).

**Acceptance:** Lathe X Mode Diameter writes X values twice those with Radius; Invert Arcs swaps G2 and G3.

### [~] Lathe tool library

**Description:** (P3) A sample library `Lathe-mm` is shipped. Tool Profile Lathe in the library tells the post processor to take the tool radius from the diameter. A **Comment** property per tool carries text for the `{$tool.comment}` macro of the tool change section, for example a simulator tool-geometry comment line (`TOOL/STANDARD,BA,A,R,IC,ITP` with back angle, angle, radius, inner circle, imaginary tool point 0 tool centre, 3 right-hand, 4 left-hand offset). Libraries are specified in [cam-styles-libraries.md](cam-styles-libraries.md).

**Acceptance:** `{$tool.comment}` in the tool change section expands to the library comment of the tool.

## Open Questions

- The reference product marks the lathe code as experimental; CutSense's lathe is also P3 and flagged experimental in the UI.
