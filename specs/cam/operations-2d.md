# CAM operations: Profile, Pocket, Drill, Engrave

WHAT: Four 2D/2.5D machining operations (MOPs): Profile, Pocket, Drill, Engrave. Type-specific properties, applicability, generator behaviour.
HOW: Shared MOP model in [operations-common.md](operations-common.md); resolution in [parameters-presets.md](parameters-presets.md). Generators emit tool centre paths in work plane, depths Stock Surface to Target Depth. Lead moves, tabs, side profile: [toolpath-features.md](toolpath-features.md). V-Carve: [operations-vcarve.md](operations-vcarve.md).

## Scope

Profile/Pocket/Drill/Engrave only. Excludes: common properties and Part (operations-common.md), resolution/presets/tool choice (parameters-presets.md), V-Carve (operations-vcarve.md), 3D/Lathe/NC file (operations-3d.md, operations-lathe.md, backplot.md), lead/tabs/side-profile detail (toolpath-features.md), nesting (nesting.md), gcode emission (../gcode/output.md, ../gcode/postprocessor.md).

## Requirements

### [X] Property applicability matrix

P=Profile, K=Pocket, D=Drill, E=Engrave, V=V-Carve. Non-applicable property not shown.

| Property | P | K | D | E | V |
|---|:-:|:-:|:-:|:-:|:-:|
| Clearance Plane, Stock Surface, Target Depth, Work Plane, Depth Increment | yes | yes | yes | yes | yes |
| Final Depth Increment | yes | yes | no (spiral: Depth Increment only) | yes | no |
| Cut Feedrate, Plunge Feedrate | yes | yes | yes | yes | yes |
| Stepover Feedrate | yes | yes | no | no | yes (flat clearing only) |
| StepOver, Cut Ordering | yes | yes | no | no | no |
| Cut Width, Inside/Outside, Corner Overcut | yes | no | no | no | no |
| Milling Direction | yes | yes | no | no | no |
| Collision Detection | yes (no effect, see below) | yes (no effect) | no | no | no |
| Max Crossover Distance | yes | yes | yes | yes | yes |
| Lead In/Out (type, angle/radius, feedrate) | yes | yes | no | no | no |
| Holding Tabs, Side Profile (+AdjustCutWidth) | yes | no | no | no | no |
| Roughing Clearance | yes | yes | yes (accepted, no effect) | yes (accepted, no effect) | no |
| Finish Stepover, Finish Stepover At Target Depth, Region Fill Style | no | yes | no | no | no |
| Optimisation Mode, Velocity Mode, Spindle Direction/Speed/Range, Tool Number, Custom MOP Header/Footer | yes | yes | yes | yes | yes |
| Drill properties | no | no | yes | no | no |
| V-Carve properties | no | no | no | no | yes |

Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`), `src/CutSense.Core/Model/MopSchema.cs` (`MopProp`)

### [X] Profile

2.5D cut inside/outside selected shapes. Uses: cutting out parts, facing edges, shallow pockets with large Cut Width.

- Inside/Outside: side of closed shapes. Open shapes: point order picks side; reversing polyline switches side.
- Cut Width > tool diameter: multiple parallel passes, spaced by StepOver (fraction of diameter), starting far side, wall pass last.
- Milling Direction: Climb, Conventional, Mixed (alternating per level). Direction set from tool centre path.
- Depth passes: Stock Surface to Target Depth by Depth Increment; last pass Final Depth Increment when set. Cut Ordering: DepthFirst (all depths of one contour) or by level (all contours per level).
- Roughing Clearance: offset away from part by amount; negative oversizes cut (offset distance reduced).
- Corner Overcut: dog-bone move into inside corners of closed shapes with straight corners.
- Tool diameter ≤0: warning, no toolpath for shape.
- Sources resolved to shapes: polylines, circles, arcs, rectangles, lines, text outlines, regions (each region shape incl. holes profiled), splines via approximation.
- Holding tabs, lead moves, side profile: Profile only, behaviour in toolpath-features.md. Limits: spiral lead-in with tabs falls back to plunge with warning; spiral lead-out unsupported (acts as none); Side Profile AdjustCutWidth unsupported with warning.
- Target depth through full stock: tabs keep part attached (toolpath-features.md).

Sources: `src/CutSense.Core/Cam/ProfileGenerator.cs` (`ProfileGenerator`), `src/CutSense.Core/Cam/SourceShapes.cs` (`SourceShapes`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`)

### [X] Pocket

Clears interior of closed boundary shapes. Nested selected shapes inside boundary are islands (material around cleared, islands remain, e.g. raised lettering).

- Region Fill Style: Horizontal Hatch, Vertical Hatch, Inside+Outside Offsets, Outside Offsets (default, progressive offsets outer boundary inward), Inside Offsets (offsets from islands outward; no islands → OutsideOffsets + warning). Margin = tool radius + Roughing Clearance; negative clearance overcuts. Fill step = StepOver × diameter. Hatch fill always includes boundary pass.
- Finish Stepover: inset wall pass; 0 = no separate finish cut. Pass last at its level. Finish Stepover At Target Depth: true = finish pass only at final depth; false = at each level.
- Milling Direction, Cut Ordering, Max Crossover Distance: as Profile/common (operations-common.md).
- Lead moves/toolpath-features: Pocket. Tangent lead-in replaced by spiral with warning; spiral lead-in only on first closed piece; spiral lead-out unsupported.
- Open shapes ignored + warning. Shape too narrow for tool (margin ≥ half width): warning, no pocket for shape.

Sources: `src/CutSense.Core/Cam/PocketGenerator.cs` (`PocketGenerator`), `src/CutSense.Core/Cam/RegionFill.cs` (`RegionFill`), `src/CutSense.Core/Cam/SourceShapes.cs` (`SourceShapes`)

### [X] Drill

Holes at points of point lists and centres of circles. Other source kinds ignored + warning.

- Drilling Method CannedCycle: one Drill move per hole with bottom depth; gcode form (G81/G82 dwell/G83 peck) chosen in postprocessor by Dwell/Peck Distance (../gcode/postprocessor.md). Peck Distance 0 = no pecking; Retract Height = retract after each peck; Dwell = pause at bottom, unit controller-dependent.
- SpiralMill_CW / SpiralMill_CCW: helical path per DepthLevels (Depth Increment = pitch; Final Depth Increment not used), radius (HoleDiameter − tool diameter)/2. HoleDiameter 0 = source circle diameter (point holes: hole diameter). Spiral Flat Base: true adds full circle at bottom (flat bottom); false omits (e.g. thread milling).
- Drill Lead Out + Lead Out Length (signed): move toward centre (positive) or away (negative) before retract, spiral milling only.
- Custom Script (CustomScript method): gcode template emitted once per hole after macro expansion; `|` = newline. Macros: `$c` clearance plane, `$d` hole diameter, `$f` plunge feedrate, `$h` Z of drill point, `$n` tool number, `$p` dwell, `$q` peck distance, `$r` retract height, `$s` stock surface, `$t` tool diameter, `$x`/`$y` drill point coordinates, `$z` target depth.
- Hole order by Optimisation Mode unless None; Start Point honoured (operations-common.md).

Sources: `src/CutSense.Core/Cam/DrillGenerator.cs` (`DrillGenerator`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`)

### [X] Engrave

Tool follows source geometry exactly, no offset, incl. source Z.

- Flat (single-Z) shapes: cut at each depth pass (DepthLevels, incl. Final Depth Increment) plus source Z.
- 3D shapes (varying Z): followed once through own Z; Target Depth not applied. Do not change Target Depth for heightmap MOPs; depth comes from source.
- Point order preserved within shape. Shape order by Optimisation Mode unless None; Start Point honoured.
- Uses: V-cutter text, narrow-tool slotting, surface projection lines, heightmaps (../cad/surface-bitmap.md).

Sources: `src/CutSense.Core/Cam/EngraveGenerator.cs` (`EngraveGenerator`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`)

### [X] Common 2D behaviours

- Feeds: plunges at Plunge Feedrate, horizontal/cutting moves at Cut Feedrate, crossover moves at Stepover Feedrate (where applicable), lead moves at lead feedrates (toolpath-features.md).
- Between paths: retract to Clearance Plane unless horizontal distance ≤ Max Crossover Distance × tool diameter; then tool stays at depth, cuts across at Stepover Feedrate. Max Crossover Distance 0 = retract always.
- Depth levels (Profile/Pocket/Engrave, Drill spiral): Stock Surface down by Depth Increment; Final Depth Increment = last pass depth when set and smaller than total depth; Target Depth above Stock Surface clamped to Stock Surface + warning.
- No valid path (e.g. tool larger than pocket, diameter ≤0): warning naming MOP, no toolpath for affected shape; no empty/invalid gcode block.
- Machining time estimate: ui/workspace.md (Drill excluded there).

Sources: `src/CutSense.Core/Cam/Toolpath.cs` (`PathWriter`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`)

### [ ] Collision Detection unions overlapping parallel toolpaths

Description: With Collision Detection on, overlapping parallel toolpaths unioned so adjacent passes do not re-cut/overlap. Delivered: property exists for Profile/Pocket, generators do not read it; Pocket collision has no effect.
Acceptance: Two overlapping Profile passes with Collision Detection on produce unioned, non-overlapping passes.

Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`)
