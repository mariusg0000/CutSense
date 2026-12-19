# Viewport

WHAT: Custom Avalonia drawing view: camera (rotate/pan/zoom/planes/free view), picking and snapping, grid/axis display, toolpath/nest display, display toggles, PDF printing output.
HOW: `src/CutSense.App/ViewportControl.cs` (custom `Control`, immediate-mode canvas drawing) over Core `src/CutSense.Core/Geometry/ViewCamera.cs` (`ViewCamera`, `ViewPlane XY/XZ/YZ`) and `src/CutSense.Core/Session/Picking.cs` (`Pick`, `Inside`, `Snap`). No OpenGL; GL backend replaceable later behind same control/camera API. View commands registered in `MainWindow.Commands.cs`; view options in `Options`.

## Scope

- In scope: camera navigation, standard planes, free view, selection interaction, snapping, grid/axis, display toggles, toolpath rendering and filtering, printing-to-PDF behaviour.
- Out of scope: stage locking/toolbox ([stages.md](stages.md)), theme token definitions ([theme.md](theme.md)), drawing/editing tool semantics ([../cad/editing.md](../cad/editing.md)), machining operations ([../cam/operations-common.md](../cam/operations-common.md)), simulator ([../cam/simulator.md](../cam/simulator.md)).

## Constraints

- Custom Avalonia control, not OpenGL; Core camera pure/testable (`ViewCamera.Project/Unproject`, cursor-fixed `ZoomAt`).
- Projection mode option (Orthographic default / Perspective with focal-length scale), 3D wireframe/backface-culling options exist in Options; defaults apply unless user changes them.

## Requirements

### [X] Rotate, pan, zoom, reset, fit, actual size

Pointer: rotate drag modes (Alt+Left, Left+Middle, Left+Right per `RotationMode`), Alt+double-click resets view, wheel zooms at cursor (cursor point stays fixed), Pan key/middle-drag and cursor keys pan, numpad/PageUp/PageDown zoom commands, Home/reset and ZoomFit commands, ActualSize command.
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`)
Sources: `src/CutSense.App/ViewportControl.cs` (`ZoomFit`)
Sources: `src/CutSense.App/ViewportControl.cs` (`ResetView`)
Sources: `src/CutSense.Core/Geometry/ViewCamera.cs` (`ViewCamera`)
Sources: `src/CutSense.App/MainWindow.Commands.cs` (`ResetView`)
Rationale: Viewport-render decision — custom Avalonia control + Core `ViewCamera`; no OpenGL, GL replaceable later without changing camera math.

### [X] Standard planes XY/XZ/YZ and Free View

Commands set top/front/side planes (`ViewportControl.SetPlane`, `ViewCamera.SetPlane`). Free View toggle (F) allows arbitrary orbit angle, not persisted; leaving free view returns to plane view.
Sources: `src/CutSense.App/ViewportControl.cs` (`SetPlane`)
Sources: `src/CutSense.App/ViewportControl.cs` (`FreeView`)
Sources: `src/CutSense.Core/Geometry/ViewCamera.cs` (`SetPlane`)
Sources: `src/CutSense.Core/Geometry/ViewCamera.cs` (`ViewPlane`)

### [X] Selection: click, toggle, rectangle, select all, move

Click picks topmost visible unlocked entity; Ctrl+click toggles; drag rectangle selects entities entirely inside (`Picking.Inside`); Ctrl+A select all visible, Ctrl+Shift+A (?) inverse/none per command table; Shift+drag freehand-moves selection; double-click entity opens edit. Space toggles visibility of selected (`toggleVisible`).
Sources: `src/CutSense.Core/Session/Picking.cs` (`Pick`)
Sources: `src/CutSense.Core/Session/Picking.cs` (`Inside`)
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`)
Sources: `src/CutSense.App/MainWindow.Commands.cs` (`SelectAll`)

### [X] Snapping: objects first, then grid

Snap candidates object-first: vertices, centres, arc endpoints, intersections, mesh surface vertices (including on locked layers for snap points), then grid minor spacing. `SnapToGrid`/`SnapToPoints` options gate each source. Pick tolerance and select-fade (`SelectFade`) applied in pick path.
Sources: `src/CutSense.Core/Session/Picking.cs` (`Snap`)
Sources: `src/CutSense.Core/Session/Options.cs` (`SnapToGrid`)

### [X] Grid and axis display

Grid drawn metric (major 10mm/minor 1mm range ±500) or inch (major 1/minor 0.0625) per options, `ShowGrid` default true; `ShowAxis` axes lines with labels. Arc display subdivision `ArcDisplayDegrees=3`; spline/text curve tolerances 0.01.
Sources: `src/CutSense.App/ViewportControl.cs` (`ShowAxis`)
Sources: `src/CutSense.Core/Session/Options.cs` (`ShowGrid`)
Sources: `src/CutSense.Core/Session/Options.cs` (`GridMetric`)

### [X] Display toggles (non-content)

Commands toggle: grid, axis, toolpaths, rapids, direction vectors, cut widths (top-view only), nests, stock. Flags on Drawing (`ShowToolpaths` etc., default true); toggling does not bump `ContentRevision`. Rapid moves distinct colour/width; direction arrows on cuts; cut-width lines only in top view; nest outlines dotted with red start triangle; stock outline; origin/start markers.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`ShowToolpaths`)
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`)
Sources: `src/CutSense.App/MainWindow.Commands.cs` (`Toggle`)

### [X] Toolpath rendering

Generated toolpaths drawn as line/arc segments with rapid dashes, direction arrows, per-type colours from view tokens (line/arc/rapid overrides in Options). Shaded/wireframe entity display and backface culling options honoured.
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`)
Sources: `src/CutSense.Core/Session/Options.cs` (`BackfaceCulling`)
Sources: `src/CutSense.Core/Session/Options.cs` (`View3DWireframe`)

### [ ] Toolpath view filter: full criteria, floating while manipulating

Description: Filter dialog supports Z-depth index and per-colour/width/alpha criteria and stays usable while view manipulated. Current implementation: simplified text/index prompt setting `ToolpathFilter.MaxIndex` only (Ctrl+F) — accepted as partial.
Acceptance: Filter by depth range and colour; view remains interactive with filter active; clear-filter restores all.

### [X] Print to PDF (system viewer)

`file.print` (Ctrl+Shift+P) builds PDF via Core `PrintPdf.Build` (border/margins/orientation, print-colour options, white-to-black), writes temp file and opens in system viewer.
Sources: `src/CutSense.Core/Io/PrintPdf.cs` (`PrintPdf`)
Sources: `src/CutSense.App/MainWindow.Files.cs` (`PrintDrawing`)

### [ ] Print dialog, preview, printer setup and scale selection

Description: Native print dialog with preview, printer selection and scale choices before printing.
Acceptance: Ctrl+Shift+P opens print dialog; preview matches PDF; chosen scale/printer honoured without temp-file viewer hop.

### [ ] Rotate-objects freehand (Shift) and angle snap rotate/mirror restrictions

Description: Shift+drag rotates selected objects freehand; rotate angle snap 30°/45° steps; mirror with Shift restricted per legacy spec. `EditTools.SnapAngles` exists for tool-side angle snapping but viewport rotate-objects gesture not verified.
Acceptance: Shift+drag rotates selection about its centre/origin; snap steps honoured when enabled.

### [ ] Bitmap-vector-only snap exclusion, window opacity, anti-alias toggle

Description: Snap excludes bitmap/vector-image entities when those layers are the only snap source; window opacity control; anti-alias on/off toggle. None verified in code.
Acceptance: Each control present in view menu/options and changes rendering/snap behaviour measurably.

### [P] Holding-tab crosses on toolpaths in view

Description: Deferred. Cross markers at holding-tab locations along cuts.
Acceptance: Tabs from Machining operations render as crosses in Toolpaths view; toggle with display controls.
Reason: Postponed — tab geometry ownership belongs to Machining spec; viewport display unverified.
