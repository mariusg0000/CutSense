# CAD surfaces, bitmaps, and heightmaps

WHAT: Defines triangle-mesh surface entities, the commands that create and edit them, bitmap entities with automatic vectorization, and the heightmap generator.
HOW: A surface is a triangle mesh whose face normals follow the right hand rule. A bitmap entity links to an image file and exposes detected edge vectors as live geometry that MOPs can use. Mesh file formats and import/export are in [io-formats.md](io-formats.md); 3D machining of surfaces is in [cam-operations-3d.md](cam-operations-3d.md). Entity basics are in [cad-entities.md](cad-entities.md).

## Scope

All P2 except where stated. Solid modelling is deliberately limited to extrusion and fill. Generic transformations (move, rotate, resize) apply to surfaces and bitmaps as to other entities ([cad-editing.md](cad-editing.md)).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P2 scope marked [X] or [~]): [cad-surface-bitmap.md](../implemented/cad-surface-bitmap.md). Not delivered: Draw surface from text file.

## Requirements

### [X] Surface entity

**Description:** (P2) A triangle mesh (vertices, faces, face normals) with the common entity properties (Tag, Transform). Sources: mesh files (STL, 3DS, RAW; see [io-formats.md](io-formats.md)) and the Draw - Surface commands below. Meshes can be shown wireframe or shaded, with back-face culling optional ([ui-viewport.md](ui-viewport.md)). Vertices serve as snap targets. Surfaces are used as sources only by the 3D Profile operation and by surface edit commands.

**Acceptance:** an imported STL appears shaded in the 3D view; its vertices are snappable.

### [X] Draw surface from mesh file

**Description:** (P2) Draw - Surface - From Mesh File inserts the surface of an STL file (the open dialog also accepts the other mesh formats of [io-formats.md](io-formats.md)).

**Acceptance:** the surface is inserted in the active layer with a new ID.

### [X] Draw surface from bitmap

**Description:** (P2) Draw - Surface - From Bitmap converts brightness levels of an image into Z heights and creates a mesh. A dialog has:
- A button to open an image file.
- **Heightmap Size:** X and Y dimensions in drawing units; a 0 in one dimension is computed from the image aspect ratio.
- **Grid Stepover:** size of each triangular facet; 0 uses one image pixel.
- **Z Height range:** min and max Z that correspond to the lightest and darkest image parts (min and max as given by the user).
- **Invert:** unticked, dark is low and light is high; ticked reverses it.
- **Create surface** inserts the mesh in the current drawing.
The result can be used with 3D operations (waterline, scanline) rather than only an engraving path as with the heightmap generator below.

**Acceptance:** a black to white horizontal gradient with Z range -5..0 gives a ramp rising from -5 to 0 across the width.

### [ ] Draw surface from text file

**Description:** (P2) Draw - Surface - From Text File reads an ASCII file where each line has nine numbers separated by spaces, the X, Y, Z of three triangle vertices, for example `0 0 0 0 20 0 30 0 0`. Each line adds one triangle. Lines that do not have nine numbers are skipped with a warning in the message window.

**Acceptance:** the example line gives a triangle with vertices (0,0,0), (0,20,0), (30,0,0).

### [X] Extrude

**Description:** (P2) Draw - Surface - Extrude creates a surface from a selected 2D line (polyline etc.) by projecting it along Z. Prompts: **Extrusion Height** (positive toward +Z, negative into the screen) and **Extrusion Steps** (number of faces around the source, more steps give smoother curves; arcs are expanded accordingly). Originally meant for holding tabs ("sprues") in 3D machining. Extrusion along another axis is done by extruding in Z and rotating the surface.

**Acceptance:** a circle extruded with height 10 and 30 steps gives a cylindrical wall 10 units high with 30 side faces.

### [X] Extrude solid

**Description:** (P2) Like Extrude but closes both ends so the result is a solid that can be exported as STL for 3D printing. Prompts: thickness and **Arc Expand Tolerance** (as for simple extrusion; the maximum deviation when arcs are converted to facets).

**Acceptance:** the exported STL of an extruded solid is watertight (every edge shared by two faces).

### [X] Fill

**Description:** (P2) Draw - Surface - Fill fills the selected closed shape with a flat surface without thickness. Prompts for **Arc Expand Tolerance**.

**Acceptance:** a filled rectangle is two triangles; a filled circle is a fan of triangles with edge deviation below the tolerance.

### [X] Plane slice (X, Y, Z)

**Description:** (P2) Edit - Surface - Plane Slice X, Y or Z creates polylines where planes normal to the chosen axis cut the selected surface. The user gives the slice interval (and range); the polylines are created in the active layer. Used to derive 2D operations (pockets of flat areas, profiles of slots) from a 3D model without redrawing it. Recommended practice: do it in a new layer so the slices can be hidden, deleted selectively, or used as 3D boundary shapes.

**Acceptance:** slicing a cylinder along Z at 5 mm intervals gives circles at each Z level; the polylines carry the Z of the slice plane.

### [X] Silhouette

**Description:** (P2) Edit - Surface - Silhouette is like Plane Slice but projects overhanging areas from higher layers downward, giving the outline that a cutter can actually reach at each level. Only for the Z axis.

**Acceptance:** for a mushroom-shaped surface, the silhouette at the stem level equals the cap outline while the plane slice equals the stem outline.

### [X] Invert faces

**Description:** (P2) Edit - Surface - Invert Faces reverses the winding and normal of every face of the selected surfaces. A normal is perpendicular to the face and its direction follows the right hand rule on the vertex order. Wrongly wound meshes appear dark because back faces are culled.

**Acceptance:** after inversion the dark mesh becomes lit and the 3D toolpaths treat the other side as outside.

### [X] Edge detect

**Description:** (P2) Edit - Surface - Edge Detect extracts, as line entities, the mesh edges that have no neighbouring face or whose neighbouring face forms an angle (sharp edges). The angle limit is a prompt value (proposed default 30 degrees).

**Acceptance:** a cube gives its twelve edges; a smooth sphere gives none.

### [X] Project lines to surface

**Description:** (P2) Edit - Surface - Project Lines to Surface projects selected 2D shapes in Z onto the selected surfaces. A **Projection Resolution** prompt sets the distance along each line at which the surface height is sampled. Where a point lies outside every surface, the minimum depth (lowest Z) over all selected surfaces is used. The result is 3D polylines, usable by Engrave operations that follow the geometry.

**Acceptance:** a straight line over a sloped plane yields a 3D line with the same slope; points off the surface go to the minimum Z.

### [X] Bitmap entity

**Description:** (P2) Draw - Bitmap asks for an image file (BMP, GIF, EXIF, JPG, PNG, TIFF) and detects edges in it, so a scanned or externally drawn shape can be used as a machining source. Changes to the image file are picked up by dependent MOPs. The image is linked, not stored in the document; the stored path is relative to the drawing file when possible (save the drawing first), and moving the drawing requires moving the image too. Convert To Polylines (Ctrl+P) breaks the link and puts the vectors into the drawing. Properties:
- **Source File:** path of the bitmap.
- **Position:** X, Y, Z of the lower-left corner.
- **Width** and **Height:** size in drawing units; defaults are computed from the pixel dimensions and stored resolution; the aspect ratio is kept on change.
- **Threshold:** brightness 0 (black) to 1 (white) deciding if a pixel is set; colour images use monochrome edge detection, so edges between colours of similar brightness may be missed.
- **Invert:** true detects edges of lighter pixels (with dark lines on a light ground the outline of the bitmap is included); false detects edges of darker pixels (only the line edges).
- **Smoothing:** true fits a spline to the raw pixel edge; false uses the raw jagged pixel edges (faster).
- **Smooth Pixels:** maximum error in pixels between spline and raw outline; smaller values follow the outline closely but are slower, give bigger splines, and may keep jagged detail; larger values give simpler smoother curves. A value of 2 usually works; values below 1 can take very long.
- **Display Bitmap** and **Display Vectors:** show the image and/or the detected edges. Vectors are snap targets only while shown.
- Tag, Transform.
Vectorization runs off the UI thread with progress reporting and a cancel option (improvement over the reference, see [product-overview.md](product-overview.md)).

**Acceptance:** a black circle on white with Invert false yields a closed circle outline; Smoothing with Smooth Pixels 2 produces a smoother outline than raw edges; the drawing opens with the image path resolved relative to the file.

### [X] Heightmap generator

**Description:** (P2) A tool in the Plugins menu that turns a bitmap into a pseudo-3D engraving path. The user opens an image in the tool window, sets options, and generates; the result is a 3D line entity (scan lines) plus an Engrave MOP linked to it, with the cutting depth taken from the line (the MOP's own Target Depth must not be changed). Options:
- **ClearPrevious:** remove the previously generated heightmap on each new generation.
- **Invert:** if true darker colours are higher, else lighter colours are higher.
- **XSize / YSize:** physical size in drawing units; a 0 YSize uses the aspect ratio.
- **XStep / YStep:** YStep is the spacing of scan lines; XStep is the spacing of points along each line; 0 means one point per pixel.
- **Zmax** (highest Z, normally 0 at the stock surface) and **Zmin** (deepest Z).
Uses: relief carving, photo engraving with a V cutter (small depth such as 0.5 mm, larger YStep to avoid overlapping scan lines, for example 0.7 mm for a 60 degree cutter at 0.5 mm), and lithophanes (inverted, deeper means thinner and brighter). Warning: the generated gcode can plunge the full heightmap depth in one go; the Engrave MOP's Depth Increment property cuts deep heightmaps in several passes ([cam-operations-2d.md](cam-operations-2d.md)). A point cloud is obtained from the generated line with Draw - Points - Step Around Geometry and exported to DXF.

**Acceptance:** a 4:3 image with XSize 120, YSize 0 and YStep 0.75 gives a 120 x 90 mm map with 120 scan lines (90 / 0.75); Zmax 0 and Zmin -10 restrict all points to Z in [-10, 0].

## Open Questions

- Edge Detect angle limit default is a proposal; the reference product does not state one.
- Slice interval prompts for Plane Slice are not specified in the reference beyond the example (5 mm); CutSense prompts for interval and optional range.
