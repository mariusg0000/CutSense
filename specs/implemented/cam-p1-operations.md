# CAM P1 operations

WHAT: Profile, Pocket, Drill, Engrave and V-Carve MOPs with the common parameter model, styles and tool libraries.
HOW: A MOP's parameters resolve through `MopContext`: explicit Value > CAM Style (operation, part, machining, default) > Auto. Generators in `CamAll.Core/Cam` return a `Toolpath` of moves; the post processor formats them.

## Scope

P1 delivered. Not delivered: 3D operations (P2), lathe (P3), nesting, NC file back-plotting, rotary.

## Behavior and Contracts

- Depth levels follow Depth Increment and Final Depth Increment; Auto Target Depth is one Depth Increment below the stock surface (or the stock thickness when a stock is defined).
- Profile: inside/outside/on, tabs, lead moves, Clearance Plane. Pocket: region fills with islands, Roughing Clearance (negative over-cuts). Drill: canned cycle (one Drill move per point with its bottom), spiral mill, custom script. Engrave: centre line of any source. V-Carve: skeleton-based depth, `VCarveMode` Simple (default; depth R / tan(A/2) limited only by the cutter reach D/2 / tan(A/2), warning when a stroke is wider; Target Depth ignored; Flat Bottom Clearing still applies) or Advanced (V cutter on the outline inset by d*tan(A/2) at Target Depth, skeleton depth for thinner strokes, corner branches rising to the outline; Flat Areas to Geometry returns the inset region for a Pocket with a flat end mill; Flat Bottom Clearing ignored), flat-bottom clearing (None / Same Tool / Flat Areas to Geometry), inlay female/male.
- Styles and tools are libraries edited on the System tab (`LibraryRows`); style rows show Default/Auto/Value state.
- Toolpath generation is single-threaded.

## Integration and Constraints

- Corner Overcut (inside profiles, dog-bone at convex corners) and holding-tab commands (autocalc, add, remove, clear) are delivered. Known gaps: Side Profile (P2), Pocket Collision Detection (no effect), Inner/Outer Tab Scale (no effect), tab dragging. Fast plunge -1 uses 0.1 mm / 0.004 in.
- MOP names with parentheses are sanitised in gcode comments.

## References

- `src/CamAll.Core/Cam/`, `src/CamAll.Core/Model/MopContext.cs`, `MopSchema.cs`, `Styles.cs`, `Tools.cs`, `src/CamAll.Core/Session/LibraryRows.cs`
- Design: [cam-operations-common.md](../design/cam-operations-common.md), [cam-operations-2d.md](../design/cam-operations-2d.md), [cam-operations-vcarve.md](../design/cam-operations-vcarve.md), [cam-styles-libraries.md](../design/cam-styles-libraries.md)
- Tests: `PocketTests.cs`, `ProfileTests.cs`, `VCarveTests.cs`, `AcceptanceTests.cs`
