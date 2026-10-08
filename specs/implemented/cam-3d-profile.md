# CAM 3D Profile

WHAT: The 3D Profile MOP on surface sources: waterline and scanline methods with back face, mold and clip area options.
HOW: `Profile3DGenerator` samples a `HeightField` built from the source meshes and returns a `Toolpath` like the 2D generators; parameters resolve through `MopContext` as in [cam-p1-operations.md](cam-p1-operations.md).

## Scope

Delivered: Waterline Rough and Finish, Horizontal and Vertical scanlines, Roughing / Finishing, Roughing Clearance, StepOver, Resolution, Back Face (Flip Axis, Zero Z), Mold, Clip Area (tool-centre rectangle), Side Profile for Profile MOPs. Specification: [cam-operations-3d.md](../design/cam-operations-3d.md).

## Integration and Constraints

- Known gaps: Selected Shapes boundary, Boundary Taper, Bull Nose corner radius, true ShapeOutline boundary for waterline, manual 3D tabs, additive mode.
- Generation is single-threaded.

## References

- `src/CutSense.Core/Cam/Profile3DGenerator.cs`, `HeightField.cs`, `SideProfile.cs`
- Design: [cam-operations-3d.md](../design/cam-operations-3d.md), [cam-toolpath-features.md](../design/cam-toolpath-features.md)
- Tests: `Profile3DTests.cs`, `SideProfileTests.cs`
