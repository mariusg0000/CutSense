# CAM toolpath features: lead moves, holding tabs, side profiles

WHAT: Defines features that modify toolpaths of 2D MOPs: lead in/out moves, holding tabs (bridges), and side profiles (slopes and radii).
HOW: Each is a composite property of a MOP ([cam-operations-common.md](cam-operations-common.md)), resolved through the style chain like other properties. The region fill patterns that Pocket and waterline roughing use are specified with the entities in [cad-entities.md](cad-entities.md). Drawing-wide tab scale settings are in [gcode-output.md](gcode-output.md).

## Scope

All P1 except where stated. Lead moves apply to Profile, Pocket and 3D Profile; holding tabs and side profiles to Profile only.

Approval (document scope): specification approved 2026-10-07; implementation not approved.

## Requirements

### [ ] Lead move properties

**Description:** (P1) **Lead In Move** and **Lead Out Move** are composites with:
- **Lead Move Type:** None, Spiral, Tangent. None: a direct plunge at the Plunge Feedrate (and a direct retract).
- **Spiral Angle:** ramp angle in degrees for Spiral and Tangent moves.
- **Tangent Radius:** radius of the tangent move.
- **Lead Move Feedrate:** feed rate of the lead move; 0 uses the Cut Feedrate.
Lead moves reduce stress on parts and tools and are essential for cutters that cannot plunge. Lead Out is P1 for Profile.

**Acceptance:** with type None the first move at each level is a plunge at Plunge Feedrate; a lead move with feed 0 runs at Cut Feedrate.

### [ ] Spiral lead

**Description:** (P1) The entry follows the path of the underlying toolpath in X and Y while Z descends from the previous level to the next target depth.
- With a non-zero **Spiral Angle** the ramp descends at that angle; after reaching the depth, a complete pass at constant Z follows. A lead in is used at each Depth Increment, which may require lifting to the clearance plane and plunging to the next lead start. A **Fast Plunge Height** in Machining options ([gcode-output.md](gcode-output.md)) speeds the descent to each level by rapid moves.
- With **Spiral Angle** 0 the angle is computed so that one depth increment is reached over one pass of the toolpath in a continuous feed move. For closed shapes the lead move replaces the toolpath at each level, and only a single constant-Z pass is added at the final depth to leave a flat base. A circle therefore produces a continuous spiral, each loop cutting one increment, followed by a circular cut at the target depth.
- A very shallow angle may need several circuits of the toolpath to reach depth.

**Acceptance:** a circle, Depth Increment 2 and target -6, Spiral Angle 0 gives three loops descending 2 per loop then one level circle at -6; Angle 15 gives a ramp of 15 degrees per level, each followed by a level pass.

### [ ] Tangent lead

**Description:** (P1) Enters or exits the stock with a circular arc of the given **Tangent Radius** meeting the toolpath start (or end) point tangentially. Particularly useful as a lead out to avoid tool marks. The **Spiral Angle** also applies: the arc plunges in Z to form a spiral segment, possibly several loops for shallow angles. Inside profile cuts with internal corners may make the default start point unsuitable; the MOP start point should then be moved away from inside corners.

**Acceptance:** with Tangent Radius 3 the first arc is tangent to the toolpath direction at the start point; Lead Out Tangent ends tangentially away from the part.

### [ ] Holding tabs

**Description:** (P1) Holding tabs (bridges) keep parts attached when cutting through the full stock depth. They are made by bending or breaking toolpaths at the lower depths. The Profile MOP has the **Holding Tabs** composite:
- **Tab Method:** None; **Automatic** (positions computed); **Manual** (positions modified or set by hand; becomes active when a tab is dragged); **Automatic (Outer)** and **Automatic (Inner)** (only the outside or only the inside shapes of regions).
- **Tab Distance:** approximate distance between automatic tabs. The number is the nearest integer to perimeter divided by tab distance, clamped between **Minimum Tabs** and **Maximum Tabs** per shape. A Tab Distance of 0 always gives the minimum number. Example: a 160 mm perimeter with distance 30 gives round(5.33)=5 tabs.
- **Size Threshold:** shapes with a perimeter less than this get no automatic tabs.
- **Height:** tab height measured from the Target Depth (stock base) up.
- **Width:** final width measured at the thinnest part. The displayed tab rectangles and gaps in the toolpath are wider than this by the tool diameter.
- **Tab Style:** **Square**, **Triangle** (all-round, easy to clean up, ramps down into the stock), **Skip** (like Square but crosses the tab top with a rapid move; for plasma cutting where the torch is not switched off).
- **Use Lead Ins:** for square tabs, inserts an extra lead in (as defined by the profile's Lead In Move) at the trailing edge to avoid a vertical plunge.
- The quick way: select a Profile MOP and use the view context menu Holding Tabs - **Autocalc** (equals Tab Method Automatic plus regeneration). **Add Tab** (right click on the source shape where the tab is wanted, then Add Tab) and **Remove Tab** (right click inside a tab rectangle) edit tabs and switch to Manual.
- Tabs are shown as rectangles around the source shapes and can be dragged. A tab with a red cross cannot be applied to any toolpath, often because it sits on a corner; moving it fixes this, and the cross disappears after regeneration.
- Guidance: bigger tabs hold securely but need cleanup; too small tabs risk the part breaking free; metals allow smaller tabs than wood or plastics.
- 3D holding tabs: not available automatically (see [cam-operations-3d.md](cam-operations-3d.md)).

**Acceptance:** a 160 mm perimeter with Tab Distance 30, Minimum 2, Maximum 4 inserts 4 tabs; dragging a tab sets Tab Method to Manual; a Skip tab has a rapid across its top.

### [ ] Inner and outer tab scale

**Description:** (P1) Machining-level properties **Inner Tab Scale** and **Outer Tab Scale** extend or contract the tab rectangle: the inner one affects the part of the rectangle toward the source shape, the outer one the part away from it. Reducing the inner scale fixes the case of a narrow source shape where the rectangle reaches the toolpath on the far side and tabs are assigned to the wrong side.

**Acceptance:** with a 5 mm wide slot shape and default scales a tab appears on the wrong side; with a reduced Inner Tab Scale it does not.

### [ ] Side profile

**Description:** (P1) The **Side Profile** composite of a Profile MOP creates pseudo-3D contours (bevels, rounds, coves) from 2D shapes:
- **Method:** **None** (perpendicular sides), **Slope** (Value = angle in degrees from vertical), **Convex Radius** (Value = radius of the convex contour), **Concave Radius** (Value = radius of the concave contour).
- **Value:** the controlling quantity; its sign matters and reversing it gives the opposite effect. For an outside profile with a positive convex radius the top edge follows the source shape and the sides swell outward with depth into a dome; with a negative value the side flares out near the top. A positive slope on an outside profile widens with depth (bevel). For inside profiles the effect is mirrored.
- **Adjust Cut Width:** false makes the toolpaths follow only the calculated profile (suited for finishing); true also machines all stock layers above and on the profile (suited for roughing).
- Typical use: bevelled edges, rounded lids, heart-shaped boxes (front and back faces in separate Parts).

**Acceptance:** with Method Slope, Value 45, outside, the toolpath at depth d is offset by d outward from the top; Value -45 flips direction; Adjust Cut Width true leaves no uncut stock above the slope.

## Open Questions

- Side Profile sign behaviour for inside cuts follows the mirror rule above; the reference documentation shows it only through sample images.
