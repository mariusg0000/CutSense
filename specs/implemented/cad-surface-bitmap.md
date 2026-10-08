# CAD surfaces, bitmaps, and heightmaps

WHAT: Delivered P2 surface entities, surface commands, bitmap entity with vectorization, and shaded surface display.
HOW: A surface is a triangle mesh in `SurfaceEntity`. Edit commands live in Core (`SurfaceCommands`, `SurfaceEdit`) and run through `Workspace` so they are undoable. A `BitmapEntity` links to an image (stored as a path relative to the drawing) and `BitmapTrace` turns pixels into closed polylines.

## Scope

Delivered: surface entity, insert from mesh file, extrude, fill, plane slice, silhouette, invert faces, edge detect, project lines, surface from bitmap, heightmap generator, bitmap entity, shaded view. Specification: [cad-surface-bitmap.md](../design/cad-surface-bitmap.md).

## Behavior and Contracts

- Mesh files (STL, 3DS, RAW, STEP) are inserted through `MeshFiles`; the surface goes into the active layer with a new ID. Vertices are snap targets.
- Bitmap entity: the traced outlines are live geometry usable as MOP sources. Smoothing is a Douglas-Peucker simplification, not a spline fit.
- Shaded view: triangles are filled back to front, shade = |normal . view direction|; back faces are culled when `BackfaceCulling` is on; `View3DWireframe` keeps edge drawing. The selected surface uses the selection colour.

## Integration and Constraints

- Bitmap vectorization runs on the UI thread without progress or cancel.
- Smoothing produces simplified polylines only.
- No in-view surface editing beyond the listed commands.

## References

- `src/CutSense.Core/Model/Entities.cs`, `BitmapEntity.cs`; `src/CutSense.Core/Geometry/BitmapTrace.cs`, `SurfaceShading.cs`; `src/CutSense.Core/Session/SurfaceCommands.cs`, `SurfaceEdit.cs`; `src/CutSense.Core/Io/MeshFiles.cs`
- Design: [cad-surface-bitmap.md](../design/cad-surface-bitmap.md), [ui-viewport.md](../design/ui-viewport.md)
- Tests: `SurfaceEditTests.cs`, `BitmapTests.cs`, `SurfaceShadingTests.cs`, `MeshTests.cs`
