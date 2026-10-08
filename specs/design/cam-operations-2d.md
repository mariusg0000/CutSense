# CAM operations: Profile, Pocket, Drill, Engrave

WHAT: Defines the four 2D/2.5D machining operations, which common properties each of them and V-Carve supports, and the properties and behaviours specific to each.
HOW: Every MOP shares the model of [cam-operations-common.md](cam-operations-common.md); this document gives the applicability matrix and the type-specific rules. Lead moves, tabs, side profiles and region fill are in [cam-toolpath-features.md](cam-toolpath-features.md).

## Scope

All P1. Toolpaths are the tool centre path in the work plane, at depths from Stock Surface down to Target Depth. Speed and feed calculation helpers are in [utilities-tools.md](utilities-tools.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cam-p1-operations.md](../implemented/cam-p1-operations.md)

## Requirements

### [ ] Property applicability matrix

**Description:** (P1) "Common" properties are those of [cam-operations-common.md](cam-operations-common.md). Per type:

| Property | Profile | Pocket | Drill | Engrave | V-Carve |
|----------|:-------:|:------:|:-----:|:-------:|:-------:|
| Name, Enabled, Primitive IDs, Style, Tag, Start Point | yes | yes | yes | yes | yes |
| Clearance Plane, Stock Surface, Target Depth, Work Plane | yes | yes | yes | yes | yes |
| Depth Increment, Final Depth Increment | yes | yes | spiral only (Depth Increment) | yes | Depth Increment only |
| Cut Feedrate, Plunge Feedrate | yes | yes | yes | yes | yes |
| Stepover Feedrate, StepOver, Cut Ordering | yes | yes | no | no | Stepover Feedrate only, for flat clearing |
| Cut Width, Inside / Outside, Corner Overcut | yes | no | no | no | no |
| Milling Direction, Collision Detection | yes | yes | no | no | no |
| Max Crossover Distance | yes | yes | yes | yes | yes |
| Lead In Move, Lead Out Move | yes | yes | no | no | no |
| Holding Tabs, Side Profile | yes | no | no | no | no |
| Roughing Clearance | yes | yes | yes (accepted) | yes (accepted) | no |
| Optimisation Mode, Velocity Mode | yes | yes | yes | yes | yes |
| Spindle Direction, Spindle Speed, Spindle Range | yes | yes | yes | yes | yes |
| Tool Number, Tool Diameter, Tool Profile | yes | yes | yes | yes | yes |
| Custom MOP Header, Custom MOP Footer, Transform (P3) | yes | yes | yes | yes | yes |
| Finish Stepover, Finish Stepover At Target Depth, Region Fill Style | no | yes | no | no | no |
| Drill-specific properties (below) | no | no | yes | no | no |
| V-Carve-specific properties | no | no | no | no | yes ([cam-operations-vcarve.md](cam-operations-vcarve.md)) |

A property that does not apply is not shown. Roughing Clearance listed for Drill and Engrave is accepted but has no effect in P1.

**Acceptance:** the property grid of each type shows exactly the properties marked yes.

### [ ] Profile

**Description:** (P1) 2.5D cut inside or outside selected shapes; typical uses: cutting out parts, facing edges, and (with large Cut Width) shallow pockets.
- **Inside / Outside** selects the side of closed shapes. For open shapes the point order picks the side; Edit - Polyline - Reverse switches it.
- **Cut Width:** if larger than the tool diameter, multiple parallel passes are cut, spaced by **StepOver** (fraction of tool diameter), from the inside or outside of the shape accordingly.
- **Milling Direction:** Climb, Conventional or Mixed (alternating). For an outside cut on a closed counter-clockwise shape, climb milling travels counter-clockwise. The direction is set from the tool centre path.
- **Depth passes:** passes from Stock Surface down to Target Depth by Depth Increment; the last pass uses Final Depth Increment if set. **Cut Ordering** chooses depth first (all depths of one contour before the next) or by level (all contours of one level before going deeper).
- **Roughing Clearance:** the toolpath is offset away from the part by this amount to leave stock.
- **Corner Overcut:** adds a move into inside corners.
- **Holding Tabs, Lead In Move, Lead Out Move, Side Profile:** see [cam-toolpath-features.md](cam-toolpath-features.md).
- Holding tabs and the target depth through the stock: when the Target Depth is the full stock depth, tabs keep the part attached.
- Entities used as sources: polylines, circles, arcs, rectangles, lines, text outlines, regions (each region shape, including holes, is profiled), splines (via approximation).

**Acceptance:** an outside Profile of a 50 x 30 rectangle with a 6 mm tool gives a toolpath rectangle 56 x 36 (corners rounded by arcs with radius 3); Inside gives 44 x 24; reversing an open polyline moves the cut to its other side.

### [ ] Pocket

**Description:** (P1) Clears the interior of closed boundary shapes. A shape containing other selected shapes treats those as islands: material around them is cleared and the islands remain (raised lettering on a plate). Properties specific to Pocket:
- **Region Fill Style:** pattern used to fill: Horizontal Hatch, Vertical Hatch, Inside+Outside Offsets, Outside Offsets (default, progressive offsets from the outer boundary inwards), Inside Offsets (offsets from islands outwards). The fill generator and parameters (Margin = tool radius, Step Over = stepover distance) are in [cad-entities.md](cad-entities.md).
- **Finish Stepover:** horizontal stepover used for the final cut around the pocket wall; 0 means no separate finish cut.
- **Finish Stepover At Target Depth:** true means the finish stepover cut is made only at the final depth; false means at each depth increment.
- **Lead In Move** for entry (a spiral or tangent ramp avoids plunging into solid stock) and **Lead Out Move** as in [cam-toolpath-features.md](cam-toolpath-features.md).
- **Milling Direction** and **Cut Ordering** as for Profile; **Max Crossover Distance** governs retracts between non-connected paths.
- Open shapes in the selection are ignored with a warning.

**Acceptance:** a pocket of a plate with a text island leaves the letters standing; with Finish Stepover 0.2 the wall is cut last with 0.2 stock removal.

### [ ] Drill

**Description:** (P1) Creates holes at the points of selected point lists and at the centres of selected circles. Properties:
- **Drilling Method:** **Canned Cycle** (G81 simple drill, G82 with dwell, G83 peck, chosen by Dwell and Peck Distance), **SpiralMill_CW**, **SpiralMill_CCW** (spiral milling with an end mill), **CustomScript**.
- **Hole Diameter:** diameter of the required hole for spiral milling; Auto takes it from the selected shapes (circle diameters).
- **Peck Distance:** incremental depth drilled before a retract; 0 means no pecking.
- **Retract Height:** for peck cycles the height to which the tool retracts after each peck.
- **Dwell:** pause at the hole bottom; the unit (seconds or milliseconds) depends on the controller.
- **Depth Increment:** pitch of the spiral (depth per loop) when spiral milling.
- **Spiral Flat Base:** if true a full circle is added at the spiral bottom to make a flat hole bottom; false avoids it (useful for thread milling).
- **Drill Lead Out** and **Lead Out Length:** for spiral milling, move toward (positive length) or away from (negative) the hole centre before retracting.
- **Custom Script:** gcode template used by CustomScript; `|` is a new line. Macros: `$c` clearance plane, `$d` hole diameter, `$f` plunge feedrate, `$h` Z of each drill point, `$n` tool number, `$p` dwell, `$q` peck distance, `$r` retract height, `$s` stock surface, `$t` tool diameter, `$x` and `$y` coordinates of each drill point, `$z` target depth. The script is emitted once per hole after macro expansion.
- Hole order follows **Optimisation Mode** (the shortest path is used for New).

**Acceptance:** two points with peck 2 and target -6 give G83 cycles with Q2 R at retract; SpiralMill_CW on a 10 mm circle with a 6 mm tool gives a spiral of radius 2 around the circle centre; CustomScript `G81 X$x Y$y Z$z R$c F$f` expands per point.

### [ ] Engrave

**Description:** (P1) The tool follows the selected geometry exactly, with no offset, including Z: the Z of each source point is added to the toolpath so a 3D line (for example a heightmap) is followed in depth. Properties: **Depth Increment** and **Final Depth Increment** (passes down to Target Depth), **Max Crossover Distance**, and the shared ones. Used for text engraving with a V cutter, slotting with narrow tools, lines from surface projection and heightmaps ([cad-surface-bitmap.md](cad-surface-bitmap.md)).
- For 3D lines with a Z contour the Target Depth is not applied as flat depth; do not change it for heightmap MOPs (the depth comes from the source).
- Closed shapes are followed in the order of their points; open shapes from start to end.

**Acceptance:** a 2D line at Target Depth -1 is cut at Z=-1; a 3D line with points at Z -0.5 and -2 is followed through both depths.

### [ ] Common behaviours

**Description:** (P1)
- Plunges are made at the Plunge Feedrate; horizontal moves at the Cut Feedrate; crossover moves at the Stepover Feedrate.
- Moves between toolpaths retract to the Clearance Plane unless the horizontal distance is within Max Crossover Distance times the tool diameter; then the tool stays at depth and cuts across.
- With **Collision Detection** on, parallel toolpaths that overlap are unioned.
- If no valid toolpath can be created (for example a tool larger than the pocket), the MOP shows a warning and creates none.
- Machining time estimate: see [ui-workspace.md](ui-workspace.md); Drill is excluded.

**Acceptance:** a pocket narrower than the tool diameter produces a warning, not an empty or invalid gcode block.

## Open Questions

- Exact 2D offset behaviour at sharp inside corners (arcs, mitres) follows the geometry kernel chosen in [platform-architecture.md](platform-architecture.md); the reference product uses arcs at outside corners.
