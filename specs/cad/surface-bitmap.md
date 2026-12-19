# CAD surfaces, bitmaps, and heightmaps

WHAT: Triangle-mesh surface entities, commands creating/editing them, bitmap entities with vectorization, and heightmap generator.
HOW: Surface is triangle mesh whose face normals follow right-hand rule. Surface commands live in Core and run through workspace so undoable. BitmapEntity links image by path relative to drawing; BitmapTrace turns pixels into closed polylines live geometry. Mesh import/export details: [io](../io/io.md). 3D machining: [operations-3d](../cam/operations-3d.md).

## Scope

All delivered P2 scope below. Solid modelling deliberately limited to extrusion and fill. Generic transformations apply to surfaces/bitmaps as other entities ([editing](editing.md)). No in-view surface editing beyond listed commands.

## Requirements

### [X] Surface entity

Triangle mesh (Vertices, Faces index triples, normals by right-hand rule on vertex order) with Tag, Transform. Sources: mesh files and Draw - Surface commands below. Shown wireframe or shaded, back-face culling optional. Vertices are snap targets. Used as source only by 3D Profile operation and surface edit commands.
Sources: `src/CutSense.Core/Model/Entities.cs` (`SurfaceEntity`), `src/CutSense.Core/Geometry/SurfaceShading.cs` (`SurfaceShading`)

### [X] Shaded surface view

Triangles filled back-to-front, shade = `|normal . view direction|`; back faces culled when `BackfaceCulling` on; `View3DWireframe` keeps edge drawing; selected surface uses selection colour.
Sources: `src/CutSense.Core/Geometry/SurfaceShading.cs` (`SurfaceShading`), `src/CutSense.App/ViewportControl.cs`

### [X] Draw surface from mesh file

Draw - Surface - From Mesh File inserts surface in active layer with new ID. File picker accepts STL, 3DS, RAW and STEP text (`.stl/.3ds/.raw/.stp/.step`). Reading via `MeshFiles`; STEP path parsed by text reader.
Sources: `src/CutSense.Core/Session/SurfaceCommands.cs` (`InsertFromFile`), `src/CutSense.Core/Io/MeshFiles.cs` (`MeshFiles`, `Read`), `src/CutSense.App/MainWindow.Files.cs`

### [X] Draw surface from text file

ASCII file, each line nine space-separated numbers: X,Y,Z of three triangle vertices, e.g. `0 0 0 0 20 0 30 0 0`. Each valid line adds one triangle. Lines without nine numbers skipped with warning. Delivered through mesh-file insert (RAW/text picker), not separate command.
Sources: `src/CutSense.Core/Io/MeshFiles.cs` (`ReadText`), `src/CutSense.App/MainWindow.Files.cs`

### [X] Draw surface from bitmap

Draw - Surface - From Bitmap converts brightness to Z heights, creates mesh usable by 3D waterline/scanline operations. Dialog: image open button; Heightmap Size X/Y in drawing units (0 in one dimension computed from image aspect); Grid Stepover (facet size; 0 = one pixel); Z Height range min/max for lightest/darkest parts as given; Invert (unticked: dark low, light high; ticked reverses).
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`SurfaceFromBitmap`), `src/CutSense.App/MainWindow.Surface.cs`

### [X] Extrude

Draw - Surface - Extrude creates surface from selected 2D line by projecting along Z. Prompts: Extrusion Height (positive +Z, negative into screen), Extrusion Steps (faces around source; arcs expanded accordingly). Extrusion along other axis: extrude in Z then rotate surface.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`Extrude`), `src/CutSense.App/MainWindow.Surface.cs`

### [X] Extrude solid

Like Extrude but closes both ends; result solid exportable as STL for 3D printing. Prompts: height, Arc Expand Tolerance (max deviation when arcs converted to facets). Closed source shapes only.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`ExtrudeSolid`)

### [X] Fill

Draw - Surface - Fill fills selected closed shape with flat surface without thickness. Prompts Arc Expand Tolerance.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`Fill`)

### [X] Plane slice (X, Y, Z)

Edit - Surface - Plane Slice X/Y/Z creates polylines where planes normal to chosen axis cut selected surface, at given slice interval; polylines created in active layer, carry Z of slice plane for Z slices. Recommended practice: do in new layer so slices can be hidden/deleted selectively/used as 3D boundaries.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`PlaneSlice`), `src/CutSense.App/MainWindow.Surface.cs`

### [ ] Plane slice range

Description: Plane Slice prompt also accepts start/end range of planes; currently only interval prompted, planes span whole surface extents.
Acceptance: Slicing cylinder along Z, interval 5, range 10..20 creates only polylines at Z = 10, 15, 20.

### [X] Silhouette

Edit - Surface - Silhouette like Plane Slice but projects overhanging areas from higher layers downward, giving outline a cutter can actually reach at each level. Z axis only, interval prompt only.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`Silhouette`)

### [X] Invert faces

Edit - Surface - Invert Faces reverses winding and normal of every face of selected surfaces. Normal perpendicular to face, direction by right-hand rule on vertex order. Wrongly wound meshes appear dark because back faces culled.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`InvertFaces`), `src/CutSense.Core/Io/MeshFiles.cs` (`Normal`)

### [X] Edge detect

Edit - Surface - Edge Detect extracts as line entities mesh edges with no neighbouring face or whose neighbouring face forms sharp angle. Angle limit is prompt value. Open meshes and angle prompt supported.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`EdgeDetect`)

### [X] Project lines to surface

Edit - Surface - Project Lines to Surface projects selected 2D shapes in Z onto selected surfaces. Projection Resolution prompt sets sampling distance along each line; resolution 0 falls back to lowest-Z-floor sampling in implementation. Point outside every surface uses minimum (lowest Z) over all selected surfaces. Result 3D polylines usable by Engrave.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`ProjectLines`)

### [X] Bitmap entity

Draw - Bitmap asks image file (BMP, GIF, EXIF, JPG, PNG, TIFF) and detects edges; scanned/externally drawn shape usable as machining source. Image linked, not stored; path relative to drawing when possible (save drawing first); moving drawing requires moving image. Live traced geometry usable as MOP source; file changes picked up by dependent MOPs (cache key: file time + parameters). Convert to Polylines breaks link, puts vectors into drawing. Properties: Source File; Position (lower-left X/Y/Z); Width/Height in drawing units (defaults from pixel dimensions/stored resolution; aspect kept on change); Threshold 0..1 (colour images use monochrome edges, similar-brightness colour edges may miss); Invert (true: edges of lighter pixels, includes bitmap outline with dark lines on light ground; false: darker pixels, line edges only); Smoothing; Smooth Pixels (max error pixels; 2 usually works; below 1 can be very long); Display Bitmap/Display Vectors; Tag, Transform.
Sources: `src/CutSense.Core/Model/BitmapEntity.cs` (`BitmapEntity`, `Create`), `src/CutSense.Core/Geometry/BitmapTrace.cs` (`BitmapTrace`), `src/CutSense.Core/Model/EntityConvert.cs` (`ToPolylines`), `src/CutSense.Core/Session/Workspace.cs` (`InsertBitmap`)

### [X] Heightmap generator

Tool in Plugins menu (Surface menu in App) turns bitmap into pseudo-3D engraving path: open image, set options, generate. Result 3D line entity (scan lines, zigzag) plus Engrave MOP linked to it; cutting depth from line (MOP Target Depth must not be changed). Options: Invert (true darker higher, else lighter higher); XSize/YSize drawing units (YSize 0 uses aspect); XStep (points along line; 0 = one per pixel)/YStep (scan-line spacing); Zmax (highest Z, normally 0) / Zmin (deepest Z). Uses: relief/photo engraving with V-cutter (e.g. depth 0.5, YStep 0.7 for 60° cutter), lithophanes inverted. Generated gcode can plunge full depth in one go; Engrave Depth Increment cuts deep maps in passes. Point cloud from generated line via Step Around + DXF export.
Sources: `src/CutSense.Core/Session/SurfaceEdit.cs` (`Heightmap`), `src/CutSense.App/MainWindow.Surface.cs`

### [ ] Heightmap ClearPrevious

Description: Option ClearPrevious removes previously generated heightmap (line + linked MOP) on each new generation. Not prompted/implemented currently; repeated generations accumulate.
Acceptance: Generating heightmap twice with ClearPrevious on leaves exactly one generated line and one linked Engrave MOP.

## Constraints

- Bitmap vectorization runs on calling/UI thread without progress or cancel; smoothing is Douglas-Peucker simplification to polylines only, no spline fit.
- Mesh surfaces used as sources only by 3D Profile operation and surface edit commands; generic transforms apply as other entities.
