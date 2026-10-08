# CAM operation: V-Carve

WHAT: Defines the V-Carve machining operation: carving closed 2D shapes (lettering, logos, outlines) with a V-shaped cutter whose depth follows the local width of the shape, flat-bottom handling where the shape is wider than the cutter or depth limit allows, and inlay (female and male) cuts.
HOW: The tool tip follows the medial axis (skeleton) of the shape. At a point whose distance to the nearest boundary is R, a cutter with included angle A cuts exactly that width when its tip is at depth R / tan(A/2) below the Stock Surface; the walls of the carved groove then meet the shape outline at the surface. The result is a 3D path of straight moves. The MOP follows the common model of [cam-operations-common.md](cam-operations-common.md). The skeleton routine belongs to the geometry kernel ([platform-architecture.md](platform-architecture.md)).

> Flat Clearing Tool replaces Flat Bottom Clearing (Same Tool removed): see [cam-parameters-presets.md](cam-parameters-presets.md). Flat clearing in depth levels: same document.

## Scope

All P1. Sources are closed 2D shapes only. Open shapes, 3D lines, and surfaces are not sources (a message names ignored entities). Carving with a flat or ball cutter is a Pocket or Engrave job ([cam-operations-2d.md](cam-operations-2d.md)). Relief carving of meshes is the 3D Profile ([cam-operations-3d.md](cam-operations-3d.md)).

Approval (document scope): specification approved 2026-10-07 (V-Carve added to the scope and set to P1 by the user on 2026-10-07); implementation not approved.

Implemented (P1 part, remaining parts not built): [cam-p1-operations.md](../implemented/cam-p1-operations.md)

## Requirements

### [ ] V-Carve operation and sources

**Description:** (P1) **V-Carve** is a MOP type, insertable from the Machining menu and the toolbar. Sources are polylines (closed), circles, rectangles, regions, and text, which is converted with the Text Curve Tolerance ([config-system.md](config-system.md)). Shape nesting follows the Pocket rules: a shape inside another is a hole, a shape inside the hole an island again (even-odd). Overlapping separate shapes are unioned before carving. Open shapes are ignored with a warning.

**Acceptance:** text "O" (outer ring and inner hole) carves only the stroke, not the counter; an open polyline in the selection is reported and ignored; two overlapping circles are carved as their union.

### [ ] Tool requirements

**Description:** (P1) The MOP needs a **V-cutter** tool: Tool Profile V-Cutter (set in the MOP or taken from the tool library, [cam-styles-libraries.md](cam-styles-libraries.md)). **Tool Vee Angle** is the included angle in degrees; 0 or Default takes the library tool's Vee Angle, a non-zero value overrides it, as with Tool Diameter. **Tool Diameter** is the cutter's largest diameter and limits the width it can cut. If the profile is not V-Cutter, or the angle is 0 or at least 180, the MOP gives an error naming the problem and makes no toolpath. Tip width is not modelled (the tip is a point).

**Acceptance:** a MOP using an End Mill tool reports the error; a library V cutter of 60 degrees is used when Tool Vee Angle is 0; Tool Vee Angle 90 overrides it.

### [ ] Depth from width

**Description:** (P1) Along the skeleton, the tip Z is Stock Surface minus R / tan(A/2), where R is the distance to the nearest boundary. The effective depth limit is the depth at which the cut diameter equals Tool Diameter, which is (Tool Diameter / 2) / tan(A/2) (Simple mode ignores Target Depth; Inlay keeps it as a limit). When the cutter limit applies, a message states it. At convex corners the skeleton reaches the corner at depth 0, giving sharp corners; at concave corners the groove is rounded by the cutter's own geometry as expected.

**Acceptance:** with a 90 degree cutter of Tool Diameter 12, a 10 wide, 40 long rectangle, Stock Surface 0 and Target Depth -6, the centre line is at Z=-5; the skeleton branch to the corner (0, 0) passes (2, 2) at Z=-2. With a 60 degree cutter and a stroke 6 wide (Tool Diameter 12), the centre depth is 3 / tan(30 degrees), about 5.196.

**Rationale:** with the tip on the skeleton, the cutter's side touches the boundary exactly; the outline stays exact, which is what a V-carve is for.

### [X] Simple and Advanced modes

**Description:** (P1) **V-Carve Mode** is **Simple** (default) or **Advanced**.
- **Simple:** the tip follows the skeleton at R / tan(A/2), so the walls meet the outline and the edges stay straight. Target Depth is an optional limit (thin material): the depth is limited to Stock Surface minus Target Depth when that is above zero (0 or a value not below the surface means no limit), then to the cutter's own reach (Tool Diameter / 2 / tan(A/2)). Where a shape is wider than that limit the floor is flat: the V cutter cuts the outline at the limit and the Flat Clearing Tool clears the floor in levels; without a flat tool a warning says so. Depth Increment passes cap the intermediate passes; the final pass is not capped. Inlay modes work as before.
- **Advanced:** the cutter runs around the outline at the Target Depth d, on the outline inset by d * tan(A/2), so the top edge of the cut falls on the outline. Where a stroke is narrower than twice that inset, the skeleton depth of the Simple mode is used, and at convex corners the tip rises along the skeleton branch to the outline corner at depth 0, keeping the corners sharp. The flat interior (the region inset by d * tan(A/2)) is not cut by this MOP: **Flat Areas to Geometry** inserts it as a region for a Pocket MOP with a separate flat end mill. Flat Bottom Clearing does not apply.

**Acceptance:** Simple, 90 degree cutter of Tool Diameter 12, 12 wide rectangle, Target Depth 0: the centre depth is 6 and the edges are at depth 0; with Target Depth -3 on a 20 x 40 rectangle the depth is 3 and a flat tool passes at Z -3. Advanced, 90 degree cutter, 30 wide rectangle, Target Depth -3: the path ring is inset 3 at Z=-3, the flat area is the 24 wide inset rectangle, a stroke 4 wide is cut at its skeleton depth 2, and a square corner reaches the outline corner at Z=0.

**Implemented:** [cam-p1-operations.md](../implemented/cam-p1-operations.md)

**Rationale:** a depth limit in the skeleton mode flattens the groove and rounds the letter edges where the stroke is wider than the limit allows; users who need a fixed depth get it in Advanced mode, where the carving geometry makes the depth independent of the stroke width. A separate flat tool gives a better floor than the V tip.

### [ ] Flat areas and limits

**Description:** (P1) This section describes the depth-limited clamp used by Inlay and by the cutter reach limit; Advanced mode replaces it with the outline ring of the previous section. Where R exceeds the depth limit times tan(A/2), the groove would be deeper or wider than allowed; the path is clamped at the limit depth and a **flat area** results (the region of the shape inset by that distance, which the clamped path alone does not clear). The property **Flat Bottom Clearing** chooses what happens: **None** (flat areas are left uncut and counted in a message) or **Same Tool** (the V cutter itself clears the flat area at the limit depth, as a pocket pass whose cut diameter is the cutter's diameter at that depth). **Flat Clearing StepOver** (fraction of that cut diameter; proposed default 0.4) sets the passes' spacing. The context command **Flat Areas to Geometry** inserts the flat areas as regions in the active layer, so a Pocket with a flat end mill can clear them for a better floor than the V tip gives; for that use set Flat Bottom Clearing to None.

**Acceptance:** a 90 degree cutter of Tool Diameter 12, Target Depth -3, on a 20 wide, 40 long rectangle: the centre line is at Z=-3; the point (5, 20) is within 3 of a path point at Z=-3 with Same Tool and not with None (the centre line covers only X from 7 to 13); Flat Areas to Geometry gives a 14 wide, 34 long region; a 6 wide stroke has no flat area.

### [ ] Depth passes

**Description:** (P1) **Depth Increment** greater than 0 makes the cut in several passes: pass k follows the full path but with Z limited to Stock Surface minus k times the increment (the cut grows deeper in steps); the final pass is the full depth. 0 cuts in one pass. Use it for hard materials or small cutters. Final Depth Increment does not apply.

**Acceptance:** Depth Increment 2 and a full depth of 5 gives passes limited at -2, -4, then the full -5.

### [ ] Toolpath construction and ordering

**Description:** (P1) The skeleton is computed with the **Tolerance** property (proposed 0.01 mm, 0.0004 in): curved boundaries are flattened with it and the resulting curved skeleton edges are approximated with straight moves within it, so the output has only straight (G1) moves. A path chain starts at a skeleton end that touches the surface (a convex corner) so the tool enters at depth 0 with no plunge; chains are joined at skeleton junctions without lifting. A closed skeleton loop without a surface end (for example a ring-shaped stroke) is entered at its shallowest point with a plunge at the Plunge Feedrate. Chains are ordered by the Optimisation Mode; moves between chains retract to the Clearance Plane unless within Max Crossover Distance. The Start Point of the MOP sets the first chain.

**Acceptance:** the letter "I" is one chain starting at a corner at Z=0 with no plunge move; a ring produces one plunge; two letters produce a retract between them.

### [ ] Inlay

**Description:** (P1) **Inlay Mode** is None, **Female**, or **Male**.
- **Female:** the shape is carved as a pocket for the insert; the Target Depth is the inlay depth, and Flat Bottom Clearing is forced to Same Tool so the floor is flat.
- **Male:** the carving covers the background around the shape: the region between the shape outline and the outline grown by **Inlay Margin**, with the shape as an island. The depth limit is Target Depth minus **Inlay Gap**, so the piece sits above the female floor and leaves a gap for glue. The male is cut as a groove around the piece; separating it from the stock (for example Profile outside) and sanding the back flush are manual steps. To glue it face down in a female cut, the geometry is mirrored with the Mirror command ([cad-editing.md](cad-editing.md)) before making the male MOP. Where Inlay Margin / 2 is less than the depth limit tan(A/2), the groove cannot reach full depth and a warning says so.
- The fit depends on the cutter's real angle and tip; a test cut is the way to tune Inlay Gap.

**Acceptance:** Female with a 90 degree cutter and Target Depth -3 gives a pocket with sloped walls ending in a 3 deep flat floor; Male with Target Depth -3, Inlay Gap 0.2, and Margin 8 gives a path around the island whose depth is clamped at 2.8 (the groove middle would be 4 deep); Margin 4 gives the warning and a maximum depth of 2.

### [ ] Display and reporting

**Description:** (P1) The toolpath is drawn as the 3D path in the colours of other toolpaths ([ui-viewport.md](ui-viewport.md)). **Show Cut Widths** shades the area cut at the stock surface (the union of discs of radius R along the path), so uncut flat areas and insufficient depth are visible. A tool tip radius is not drawn. The message window reports the effective depth limit, the number of flat areas, the toolpath length, and ignored entities.

**Acceptance:** with Flat Bottom Clearing None, the flat areas are visibly unshaded; the message window states the number of flat areas.

### [ ] Applicable properties

**Description:** (P1) V-Carve uses the common properties marked in the matrix of [cam-operations-2d.md](cam-operations-2d.md): Name, Enabled, Primitive IDs, Style, Tag, Start Point, Clearance Plane, Stock Surface, Target Depth, Work Plane, Depth Increment, Cut Feedrate, Plunge Feedrate, Stepover Feedrate (flat clearing only), Max Crossover Distance, Optimisation Mode, Velocity Mode, Spindle Direction, Spindle Speed, Spindle Range, Tool Number, Tool Diameter, Tool Profile, Custom MOP Header, Custom MOP Footer, Transform (P3). Specific: Tool Vee Angle, Tolerance, Flat Bottom Clearing, Flat Clearing StepOver, Inlay Mode, Inlay Margin, Inlay Gap. Lead moves, holding tabs, side profile, Roughing Clearance, Milling Direction, and Collision Detection do not apply.

**Acceptance:** the property grid shows exactly these properties; Inlay Margin and Inlay Gap are shown only when Inlay Mode is not None.

## Open Questions

- The exact skeleton algorithm (segment Voronoi diagram or an offset-based approach) is chosen in implementation planning; it must meet the 1e-6 agreement stated in [platform-architecture.md](platform-architecture.md).
- Sharp-tip cutters with a small flat tip (common for fine work) are not modelled; a Tip Diameter property may be added later.
