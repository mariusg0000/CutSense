# CAM P1 operations

WHAT: Profile, Pocket, Drill, Engrave and V-Carve MOPs with the common parameter model, presets and tool libraries.
HOW: A MOP's parameters resolve through `MopContext`: own Value > the MOP's preset > Auto (computed) > schema default (`PresetResolver`, `PropState` Inherit/Value). Presets exist on the MOP only (`Mop.Preset`); Part and Machining hold no style or tool defaults. Generators in `CutSense.Core/Cam` return a `Toolpath` of moves; the post processor formats them.

## Scope

P1 delivered. Not delivered: 3D operations (P2), lathe (P3), nesting, NC file back-plotting, rotary.

## Behavior and Contracts

- Depth levels follow Depth Increment and Final Depth Increment; Auto Target Depth is one Depth Increment below the stock surface (or the stock thickness when a stock is defined).
- Profile: inside/outside/on, tabs, lead moves, Clearance Plane. Pocket: region fills with islands, Roughing Clearance (negative over-cuts). Drill: canned cycle (one Drill move per point with its bottom), spiral mill, custom script. Engrave: centre line of any source. V-Carve: skeleton-based depth, `VCarveMode` Simple (default; depth R / tan(A/2) limited only by the cutter reach D/2 / tan(A/2), warning when a stroke is wider; Target Depth ignored; Flat Clearing Tool still applies) or Advanced (V cutter on the outline inset by d*tan(A/2) at Target Depth, skeleton depth for thinner strokes, corner branches rising to the outline; Flat Areas to Geometry returns the inset region for a Pocket with a flat end mill; Flat Clearing Tool ignored), flat clearing, inlay female/male.
- Tool comes from the library: `Mop.ToolNumber` references a tool of the Machining's tool library (V-Carve lists V-cutters only, Lathe lathe tools only, others all but lathe tools); diameter, profile and vee angle are read from it. A missing tool or number gives an error and no toolpath. A new MOP takes the first matching tool.
- V-Carve Flat Clearing Tool (None or a non-V library tool) adds a follow-up toolpath (`Toolpath.FollowUp`/`FollowUpTool`) cleared with that tool; `GcodeProducer` emits it as a second job with a tool change. Simple: flat areas left by the depth limit (optional Target Depth, shown in both modes, 0 or above the surface = no limit; then the cutter reach), with a warning when there is no flat tool; Advanced: the inset interior; Female inlay: the floor. Flat Clearing StepOver is a fraction of the flat tool diameter. Flat Clearing Depth Increment (own property, 0 = one pass at the floor; independent of the MOP Depth Increment, which is for the V cutter) cuts the follow-up in levels c = k * increment, then the floor; at each level the tool centres stay in the region inset by c * tan(A/2) + tool radius and inside the material the V pass left (region inset by (2 * floor - c) * tan(A/2)) widened by the tool radius, so islands start at their own height. With a flat tool Simple also runs the V cutter along the outline at the floor depth. The viewport draws the follow-up cut width with the flat tool diameter. Limit: V cones along the skeleton inside the flat area are not subtracted, so some air is re-cut. With None and Female inlay a warning says the floor is not cleared. Flat Areas to Geometry stays a manual alternative.
- Presets (`.campresets`) and tools are libraries edited on the System tab (`LibraryRows`). Inspector actions Save as preset (own values to a new preset) and Update preset (own values into the current preset, which become inherited) are `Workspace.SavePreset`/`UpdatePreset`.
- Toolpath generation is single-threaded.

## Integration and Constraints

- Corner Overcut (inside profiles, dog-bone at convex corners) and holding-tab commands (autocalc, add, remove, clear) are delivered. Known gaps: Side Profile (P2), Pocket Collision Detection (no effect), Inner/Outer Tab Scale (no effect), tab dragging. Fast plunge -1 uses 0.1 mm / 0.004 in.
- MOP names with parentheses are sanitised in gcode comments.

## References

- `src/CutSense.Core/Cam/`, `src/CutSense.Core/Model/MopContext.cs`, `MopSchema.cs`, `Presets.cs`, `Tools.cs`, `src/CutSense.Core/Session/LibraryRows.cs`
- Design: [cam-operations-common.md](../design/cam-operations-common.md), [cam-operations-2d.md](../design/cam-operations-2d.md), [cam-operations-vcarve.md](../design/cam-operations-vcarve.md), [cam-styles-libraries.md](../design/cam-styles-libraries.md), [cam-parameters-presets.md](../design/cam-parameters-presets.md)
- Tests: `PocketTests.cs`, `ProfileTests.cs`, `VCarveTests.cs`, `AcceptanceTests.cs`
