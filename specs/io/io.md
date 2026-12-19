# File formats: import, export, printing

WHAT: Open dispatch, command line, DXF/mesh/STEP/Gerber/bitmap/gcode import, DXF/STL export, print-to-PDF, text encoding and numbers.
HOW: `MainWindow.OpenPath` dispatches by extension; Core readers in `src/CutSense.Core/Io` convert to drawing/model objects; exporters read visible model geometry. Native format in [../document/document.md](../document/document.md); options in [../config/config.md](../config/config.md); NC File semantics in [../cam/backplot.md](../cam/backplot.md); print view behaviour cross-link [../ui/viewport.md](../ui/viewport.md); gcode writing in [../gcode/output.md](../gcode/output.md).

## Scope

- In scope: file open/import/export dispatch and delivered format subsets, print PDF facts, encoding/numbers.
- Out of scope: native `.cts` format ([../document/document.md](../document/document.md)); viewport camera/display and print UI ([../ui/viewport.md](../ui/viewport.md)); NC File MOP display semantics ([../cam/backplot.md](../cam/backplot.md)); gcode production ([../gcode/output.md](../gcode/output.md)).

## Constraints

- Importers convert to entities/surfaces; exporters use visible layers/entities only.
- Extension matching case-insensitive where dispatch compares extensions.
- STEP input decoded Latin1; other explicit text writers UTF-8 without BOM.
- Gerber arcs assume G75 multi-quadrant mode.
- Print PDF fixed one-page A4, top view, fit to margins, never enlarged.

## Requirements

### [X] Open dispatch: dialog and command line, single file
`.dxf` (case-insensitive) new DXF drawing; mesh extensions `.stl/.3ds/.raw/.stp/.step` new mesh drawing; gcode extensions `.nc/.ngc/.txt/.tap/.gcode` new NC File drawing; else native open. Parse failure logged `Cannot open <path>: ...`; current drawing replaced only after successful read/adopt path.
Sources: `src/CutSense.App/MainWindow.Files.cs` (`OpenPath`)
Sources: `src/CutSense.Core/Io/MeshFiles.cs` (`IsMesh`)

### [ ] Drag-and-drop files and multiple sequential opening
Description: Files dropped on window use same dispatcher; several dropped files open one after another.
Acceptance: Dropping `.dxf`, `.stl`, `.nc` files each yields expected result without File Open; multiple dropped files open sequentially.

### [ ] Any-extension gcode fallback
Description: Unknown extension treated as gcode/NC File, except bitmap images.
Acceptance: File `part.XYZ` opens as NC File MOP; PNG does not create NC File MOP.

### [ ] Bitmap open/drop dispatch into current drawing
Description: Opening or dropping `.png/.jpg/.bmp/.gif/.tif` inserts bitmap entity into current drawing instead of native open attempt.
Acceptance: Dropping PNG inserts bitmap at origin in current drawing and creates no NC File MOP.

### [X] Command-line file at startup
First plain argument opened at startup through same dispatch; `--system <folder>` consumed as system-folder override.
Sources: `src/CutSense.App/App.axaml.cs` (`OnFrameworkInitializationCompleted`)
Sources: `src/CutSense.App/MainWindow.axaml.cs` (`OpenFileAtStart`)

### [ ] File associations for `.cts`
Description: Installer or Tools command registers `.cts` with running installation; double-click opens drawing.
Acceptance: After registering, double-clicking `.cts` file starts app with that drawing.

### [ ] Drawing template applied to non-native imports
Description: Native New applies template; DXF/mesh/Gerber adopt bypasses template format/properties, mesh uses configured drawing units only.
Acceptance: Non-native import into template-defined format/properties keeps template properties unless file units explicitly override under DXF rule.

### [X] DXF import core
ASCII DXF: LINE, ARC, CIRCLE, LWPOLYLINE, POLYLINE 2D with bulge, POINT, SPLINE, TEXT, MTEXT; INSERT blocks expanded incl. nested depth 16, rotation/scale/base, block layer `0` inherits insert layer. Layers name + ACI colour, sign gives visibility, flag 4 locked. `$INSUNITS` 1=inch, 4=mm, else unset. Unsupported types skipped and counted grouped by type in message.
Sources: `src/CutSense.Core/Io/DxfReader.cs` (`Read`)

### [ ] DXF import remaining: 3DFACE/HATCH/mesh and units-differ dialog
Description: 3DFACE and polyface/polygon mesh to surface, HATCH boundaries to polylines not delivered; units dialog when DXF units differ from template not delivered.
Acceptance: Sample DXF with 3DFACE/HATCH imports surface/boundary polylines; differing `$INSUNITS` prompts before import.

### [X] DXF export AC1009 visible geometry
AC1009 header and `$INSUNITS`; visible layers/entities only, layer names sanitised with nearest ACI colour. LINE/POINT direct; similarity-transformed circle/arc kept; spline/rectangle/region and non-similarity circle/arc become POLYLINE/bulges; TEXT only when transform is translation, else outline polylines. Toolpaths not exported by this command.
Sources: `src/CutSense.Core/Io/DxfWriter.cs` (`Write`)
Rationale: DXF AC1009/R12 decision — read by nearly all tools, lowest-common-denominator compatibility; rotated/scaled text as outlines avoids font dependency. Tradeoff: some entity types/transforms lose fidelity as polylines.

### [ ] Export 3D Polylines option
Description: DXF option, default off, writes every polyline vertex with Z code 30 as 3D polyline. Currently VERTEX always writes Z; no config option found.
Acceptance: Option off writes 2D polylines without per-vertex Z; on writes Z at every vertex.

### [P] Export toolpaths to DXF
Description: Part context command writes Part toolpaths as DXF polylines; arc keep/convert follows current post arc settings; Export 3D Polylines applies.
Acceptance: One Profile Part exports DXF polyline following toolpath; arc-to-lines post yields no bulges.
Reason: Postponed — command absent; single-MOP workaround is Toolpath To Geometry in [../cam/backplot.md](../cam/backplot.md), then normal DXF export.

### [X] Mesh import STL, 3DS, RAW
One surface per mesh; STL binary detected by exact size else ASCII; 3DS one surface per object; RAW/text nine numbers per line, bad lines skipped with warning. Normals recomputed from vertex order. Drawing units applied; mesh file has no units.
Sources: `src/CutSense.Core/Io/MeshFiles.cs` (`Read`)

### [ ] 3DS object transforms applied
Description: 3DS object matrices ignored; vertices used as stored.
Acceptance: 3DS file with translated/rotated objects imports surfaces at transformed positions.

### [X] Mesh insert into current drawing
Surface From Mesh File inserts mesh/STEP surfaces into current drawing as one undoable operation; zero surfaces throws/logs error.
Sources: `src/CutSense.Core/Session/SurfaceCommands.cs` (`InsertFromFile`)

### [X] STL export visible surfaces
Binary STL, transforms applied, normals recomputed; only surfaces on visible layers exported, non-surfaces ignored. Command guarded by visible-surface count > 0.
Sources: `src/CutSense.Core/Io/MeshFiles.cs` (`WriteStl`)
Sources: `src/CutSense.Core/Session/SurfaceCommands.cs` (`Visible`)
Sources: `src/CutSense.App/MainWindow.Commands.cs` (`MainWindow`)

### [ ] No-visible-surfaces STL export reason
Description: Export STL guard exists, but no message names reason when no visible surfaces.
Acceptance: With no visible surfaces, command disabled and message window/help explains no visible surfaces.

### [X] STEP import core, pure C#
ADVANCED_FACE plane/cylinder/cone triangulated in `(u,v)`, one surface per shell; circle edges sampled to STEP Resolution chord deviation (default 0.05 drawing units); file length unit converted incl. inch.
Sources: `src/CutSense.Core/Io/StepFiles.cs` (`Read`)
Sources: `src/CutSense.Core/Session/Options.cs` (`StepResolution`)
Rationale: P2 pure-C# decision — no OpenCascade/native kernel, avoids packaging cost in single .NET app. Tradeoff: unsupported faces skipped with warning, see gap below.

### [ ] STEP remaining geometry
Description: Sphere, torus, B-spline faces skipped with warning; assembly placements not applied; wire geometry not imported.
Acceptance: STEP assembly/sphere/wire sample imports placed surfaces/curves instead of skipping.

### [X] Gerber/Excellon import core, pure C#
Separate multi-file Gerber command adopts new drawing. RS-274X units, apertures C/R/O/P, D01-D03, G01/G02/G03, G36/G37 regions, LPD/LPC; Excellon metric/inch tools/hits to point list per tool. One layer per Gerber file; units from first file. Options Flatten, SubtractLayers, UnionLayers, UnionTraces (defaults false/true/false/false); any option on outlines traces, all off keeps centreline trace sections.
Sources: `src/CutSense.Core/Io/GerberFiles.cs` (`Read`)
Sources: `src/CutSense.Core/Io/GerberFiles.cs` (`GerberOptions`)
Rationale: P2 pure-C# decision — no native kernel; Gerber boolean/outline processing reuses Clipper already used for 2D offsets/unions.

### [ ] Gerber/Excellon remaining subsets
Description: Macro apertures, G74 single-quadrant arcs, Excellon slots, zero-suppression variants not read.
Acceptance: Files using each omitted feature import expected flashes/routes/slots/hits.

### [X] Bitmap insert command and relative link
Draw Bitmap inserts image into current drawing at 1 unit/pixel, origin lower-left; unreadable image throws. Source rebased relative on save; vectors traced from linked file.
Sources: `src/CutSense.Core/Model/BitmapEntity.cs` (`Create`)
Sources: `src/CutSense.Core/Model/BitmapEntity.cs` (`Vectors`)
Sources: `src/CutSense.Core/Model/BitmapEntity.cs` (`Rebase`)

### [ ] Missing bitmap file message and placeholder
Description: Missing image yields empty vectors silently; no message naming path or placeholder delivered in bitmap entity path.
Acceptance: Save/reload with image moved shows placeholder and message naming missing path, drawing remains intact.

### [X] Gcode files with listed extensions open as NC File MOP
Open dispatch lowercases extension and matches `.nc/.ngc/.txt/.tap/.gcode`; new drawing gets one NC File MOP. Gcode output only via Produce Gcode in [../gcode/output.md](../gcode/output.md).
Sources: `src/CutSense.App/MainWindow.Files.cs` (`OpenGcode`)

### [X] Print to PDF delivered facts
One-page A4 PDF built from top view visible layers/entities, layer colour and pen width; fit to margins, never enlarged beyond true size; orientation and margins/border/colour/line-width-scale options. File Print writes temp `CutSense-print.pdf` and opens system viewer.
Sources: `src/CutSense.Core/Io/PrintPdf.cs` (`Build`)
Sources: `src/CutSense.App/MainWindow.Files.cs` (`PrintDrawing`)
Rationale: P2 pure-C#/system-viewer decision — hand-written PDF + system viewer owns print dialog, smallest change. Tradeoff: no in-app preview/scale controls, see gap. View integration: [../ui/viewport.md](../ui/viewport.md).

### [ ] In-app print preview, printer setup, paper and scale choice
Description: Print dialog/preview with printer selection, paper size beyond A4, scale choices, Printer Units/Setup.
Acceptance: File Print opens preview matching PDF; chosen printer/paper/scale honoured without temp-file viewer hop.

### [X] Encoding and invariant numbers on explicit writers/parsers
Drawing/library/gcode explicit writes UTF-8 without BOM via temp+rotate pattern where used; DXF/gcode numbers invariant culture; post and DXF parsers normalise CRLF. Gcode line ending from post End Of Line option in [../gcode/postprocessor.md](../gcode/postprocessor.md).
Sources: `src/CutSense.Core/Io/DrawingFile.cs` (`Save`)
Sources: `src/CutSense.Core/Io/LibraryFiles.cs` (`Save`)
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`Write`)
Sources: `src/CutSense.Core/Io/DxfWriter.cs` (`Write`)
Sources: `src/CutSense.Core/Post/PostDefinition.cs` (`Parse`)
