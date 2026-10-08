# File input and output formats

WHAT: Defines which file types CamAll opens, imports, and exports, how files are dispatched by extension, drag and drop and command-line opening, and the rules each format follows.
HOW: Every importer converts to the entity model of [cad-entities.md](cad-entities.md) or [cad-surface-bitmap.md](cad-surface-bitmap.md); every exporter reads only visible geometry from the same model. The native format is owned by [document-model.md](document-model.md); this document owns everything else. Unknown extensions fall back to the gcode reader.

## Scope

File - Open, drag and drop, command line, File - Export, and the file dialogs of the Draw - Surface commands. Printing is only referenced ([ui-viewport.md](ui-viewport.md)). Gcode writing is in [gcode-output.md](gcode-output.md). Import options live in [config-system.md](config-system.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P2 scope marked [X] or [~]): [io-p2-formats.md](../implemented/io-p2-formats.md) (STEP, Gerber, print); mesh and bitmap import in [cad-surface-bitmap.md](../implemented/cad-surface-bitmap.md).

Implemented (P1 part, remaining parts not built): [document-session.md](../implemented/document-session.md)

## Requirements

### [ ] Open dispatch

**Description:** (P1) File - Open, drag and drop of files onto the window, and files named on the command line all use the same dispatcher by extension:

| Extension | Result | Phase |
|---|---|---|
| `.camall` | native drawing replaces the current one | P1 |
| `.dxf` | new drawing from DXF geometry | P1 |
| `.stl`, `.3ds`, `.raw` | new drawing with a surface entity | P2 |
| `.stp`, `.step` | new drawing with surface entities | P2 |
| `.gbr` and Excellon drill files | new drawing from Gerber geometry | P2 |
| bitmap images (`.png`, `.jpg`, `.bmp`, `.gif`, `.tif`) | a bitmap entity is inserted into the current drawing | P2 |
| any other extension (`.nc`, `.ngc`, `.tap`, `.gcode`, `.txt`, ...) | treated as gcode and opened as an NC File MOP | P3 |

Opening a non-native file applies the Drawing Template's format and properties ([document-model.md](document-model.md)). The file dialog has one filter per family plus "all files"; extension matching is case-insensitive on every platform. Several dropped files are opened one after the other. A file that fails to parse produces a message-window error naming the file and the first offending line or record, and leaves the current drawing untouched.

**Acceptance:** dropping a `.dxf`, a `.stl`, and a `.nc` file each yields the expected result; a file named `part.XYZ` opens as gcode; dropping a PNG inserts a bitmap and does not create an NC File MOP.

**Rationale:** the fallback to gcode lets any controller-specific extension work without a configuration list; bitmaps are explicitly excluded from the fallback because an image is never gcode.

### [ ] Command-line and associations

**Description:** (P1) Files passed on the command line are opened at start. The installer, or on request the command Tools - Set file associations ([utilities-tools.md](utilities-tools.md)), registers `.camall` with the running installation so a double click opens it. Folder paths with spaces and relative paths are accepted.

**Acceptance:** `camall drawing.camall` starts and shows the drawing; a path with spaces opens correctly.

### [ ] DXF import

**Description:** (P1) Reads ASCII DXF up to the AutoCAD 2000 level. Supported entity types become CamAll entities: LINE to line, ARC and CIRCLE to arc and circle, LWPOLYLINE and POLYLINE (2D, with bulge) to polyline, POINT to point, SPLINE to spline (P1: 2D; 3D splines P2), TEXT and MTEXT to text, INSERT (blocks) expanded in place including rotation, scale, and nested blocks, 3DFACE and polyface/polygon meshes to surface (P2), HATCH boundaries to polylines (P2). DXF layers become layers with name and colour; the colour index maps to a colour value. Units: the DXF `$INSUNITS` header sets the drawing units when the new drawing has none set by the template; otherwise a dialog asks only when the units differ from the template. Entities of unsupported types are skipped and counted in one message.

**Acceptance:** a DXF with a rotated block insertion shows the block rotated; a polyline with a bulge segment shows an arc segment; skipped unsupported entities are counted in the message window.

### [ ] DXF export

**Description:** (P1) File - Export - To DXF writes the visible layers as an AC1009 (AutoCAD R11/R12) file, the oldest widely accepted level, to give the best compatibility with other CAD and CAM tools. Entities that AC1009 cannot hold, or that cannot represent their transform, are converted to polylines: rectangles, regions (outline per boundary), rotated text, and circles or arcs under a transform that is not a similarity. Unrotated text stays a DXF text object (font information is lost; the user converts text to polylines first when the font matters). Layers keep name and colour. The configuration option **Export 3D Polylines** (DXF Options, P2, default off) writes every polyline with a Z value at each point (3D polylines) for target controllers that ignore Z offsets; some laser software misreads such files, hence the default. Toolpaths are never exported by this command; see Export toolpaths.

**Acceptance:** exporting a drawing with a rotated rectangle writes a closed polyline; re-importing the file gives the same outline within 1e-6 drawing units; hidden layers are absent.

**Rationale:** a lowest-common-denominator DXF level avoids compatibility problems at the cost of losing some entity types; the conversion rules are listed so the loss is predictable.

### [ ] Export toolpaths

**Description:** (P3) The Part context command **Export - Toolpaths to DXF** writes the Part's toolpaths as polylines into a DXF file. Arc handling (keep arcs, convert to lines) follows the current post processor's arc settings ([gcode-postprocessor.md](gcode-postprocessor.md)). Toolpaths of a single MOP can instead be converted into drawing geometry with Toolpath to geometry ([cam-ncfile-backplot.md](cam-ncfile-backplot.md)) and then exported with the normal DXF export. The option **Export 3D Polylines** applies here too.

**Acceptance:** exporting a Part with one Profile produces a DXF whose polyline follows the toolpath; with the post processor set to convert arcs to lines, no bulges are written.

### [X] Mesh import (STL, 3DS, RAW)

**Description:** (P2) `.stl` (binary and ASCII), `.3ds` (3D Studio, meshes with geometry and transforms; materials and textures are ignored), and `.raw` (triangle list of nine floats per face) become one surface entity per mesh. Face normals are recomputed from the vertex order by the right hand rule, so inverted meshes can be corrected with Invert Faces ([cad-surface-bitmap.md](cad-surface-bitmap.md)). Units follow the drawing units (a mesh has none). Draw - Surface - From Mesh File inserts the same into the current drawing instead of replacing it.

**Acceptance:** opening an ASCII and a binary STL of the same solid gives the same surface; a 3DS file with two objects gives two surfaces.

### [ ] Mesh export (STL)

**Description:** (P2) File - Export - To STL merges all surface entities of visible layers into a single triangle mesh file (binary STL). Transforms are applied; non-surface entities are ignored. If there are no visible surfaces the command is disabled and says why in the message window.

**Acceptance:** exporting two visible surfaces gives one file with the sum of their triangles; a surface on a hidden layer is excluded.

### [~] STEP import

**Description:** (P2) `.stp` and `.step` files (solid and surface models) are converted to triangle meshes, one surface per solid or shell, using the configuration option **STEP Resolution** (default 0.05, in millimetres, a chord-deviation limit) ([config-system.md](config-system.md)). The file's own length unit is converted to the drawing units. Curves in the file (wire geometry) become polylines or splines. Assemblies are flattened with their placements applied. The kernel is chosen in [platform-architecture.md](platform-architecture.md); STEP support depends on it.

**Acceptance:** a STEP file of a cylinder in inches opened in a millimetre drawing has the correct diameter; a smaller STEP Resolution gives more triangles.

### [~] Gerber and drill import

**Description:** (P2) RS-274X Gerber (`.gbr` and the usual PCB layer extensions) is imported as polylines and regions, one CamAll layer per Gerber file/layer. Excellon drill files import as point lists on a layer. Four configuration options control processing ([config-system.md](config-system.md)): **Gerber - Flatten** (flatten all layers into a single unioned layer), **Gerber - Subtract Layers** (clear polarity layers are subtracted from previous layers), **Gerber - Union Layers** (union all shapes in each layer), **Gerber - Union Traces** (union each trace; if false, traces stay as line and arc sections). Aperture shapes (circle, rectangle, obround, polygon) and regions are supported; macro apertures are P3.

**Acceptance:** a two-layer Gerber with Union Traces off keeps line and arc sections; with Flatten on, exactly one layer results.

### [X] Bitmap files

**Description:** (P2) Opening or dropping an image inserts a bitmap entity ([cad-surface-bitmap.md](cad-surface-bitmap.md)) at the origin. Transparent pixels are treated as white. The drawing stores the file as a relative link; if the file is missing at load time, the entity shows a placeholder and a message names the path.

**Acceptance:** save and reload with the image moved gives a message naming the missing path and an intact drawing.

### [ ] Gcode files

**Description:** (P3) Gcode files are opened as NC File MOPs; see [cam-ncfile-backplot.md](cam-ncfile-backplot.md). Gcode output files are produced only through Produce Gcode ([gcode-output.md](gcode-output.md)); the default extension is set by the **Default GCode Extension** option.

**Acceptance:** see [cam-ncfile-backplot.md](cam-ncfile-backplot.md).

### [~] Printing and export of the view

**Description:** (P2) Printing is specified in [ui-viewport.md](ui-viewport.md). No other graphic export (image, PDF, SVG) is required; the operating system's print-to-PDF covers PDF.

**Acceptance:** see [ui-viewport.md](ui-viewport.md).

### [ ] Text encoding and numbers

**Description:** (P1) All text files read or written by the application (native, libraries, post processors, gcode) are UTF-8 without a byte-order mark, with LF or CRLF accepted on input; gcode output uses the line ending set in the post processor ([gcode-postprocessor.md](gcode-postprocessor.md)). Numbers in files use the invariant culture (dot as decimal separator) independent of the operating system's locale.

**Acceptance:** switching the system locale to a comma-decimal locale does not change the saved file or the gcode output.

## Open Questions

- Level of HATCH, dimension, and leader support in DXF import is limited to boundary geometry in P2; wider support is not required.
- STEP assembly handling beyond placement flattening is not specified.
