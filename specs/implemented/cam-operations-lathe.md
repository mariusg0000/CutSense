# CAM operations: Lathe

WHAT: The Lathe MOP turns an open profile line (roughing passes, then a following cut) and the shipped Lathe post writes it as lathe X and Z. Experimental, as in the design.
HOW: `LatheGenerator` keeps the moves in drawing coordinates (Z = 0) with the profile drawn as seen from the lathe front; `GcodePost.ToMachine` converts them to X (radius, or diameter) and Z when the MOP is a Lathe MOP. Specification: [cam-operations-lathe.md](../design/cam-operations-lathe.md).

## Scope

Delivered: Machining - Lathe (experimental), the Lathe properties, the Stock Surface Auto rule, the `Lathe` post and the post options Lathe X Mode and Lathe Tool Radius Offset.

## Behavior and Contracts

- Insert: Work Plane XZ and Tool Profile Lathe are set on the new MOP. A Work Plane other than XZ and a Clearance Plane not above the Stock Surface are warnings.
- Radius = Machining Origin Y minus drawn Y; the axis position is `Part.MachiningOrigin` else `Machining.MachiningOrigin`. Stock Surface, Clearance Plane and Depth Increment are radii.
- Cut Direction: Right Hand orients the profile toward decreasing Z, Left Hand toward increasing Z.
- Roughing: one pass at each Depth Increment below the Stock Surface, down to the profile plus Roughing Clearance, over the axial intervals where the profile lies below that radius; then the following cut at the profile radius plus Roughing Clearance (radial offset). Finishing makes only the following cut. Depth Increment 0 makes only the following cut.
- Lathe Lead In/Out Length: 45 degree approach before and back-away after the following cut; 0 disables.
- Stock Surface Auto: half the stock Y size.
- Post: X = radius times 2 with Lathe X Mode Diameter (the `Lathe` post default; Radius also), Z = distance along the axis from the origin, no Y. Lathe Tool Radius Offset moves X by minus the tool radius and Z by minus (Right Hand) or plus (Left Hand) the tool radius. `{$xmode}` writes the `X Mode Diameter` or `X Mode Radius` code. `{$clearance}` of a Lathe MOP moves X, so the Clearance Plane Axis follows the MOP type.

## Integration and Constraints

- Not delivered: Invert Arcs and Arc Output (arcs are flattened to lines in the generator, so no arcs reach the post), the Mach3-Turn, Mach3-Turn-CV and EMC2-Turn samples (one `Lathe` post is shipped), the `Lathe-mm` tool library and the tool Comment property with `{$tool.comment}`, cylindrical stock display.
- The following cut offsets the profile radially, not along its normals; steep flanks leave slightly more or less stock than the clearance value.

## References

- `src/CutSense.Core/Cam/LatheGenerator.cs`, `src/CutSense.Core/Post/GcodePost.cs` (`ToMachine`, `Clearance`), `src/CutSense.Core/Post/DefaultPosts.cs`, `src/CutSense.Core/Session/Workspace.cs` (`AddMop`), `tests/CutSense.Tests/LatheTests.cs`.
