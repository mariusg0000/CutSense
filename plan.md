# Plan: CamAll P1 implementation

Objective: implement phase P1 of the specifications (`specs/design/`): 2D/2.5D CAD, Profile, Pocket, Drill, Engrave, V-Carve, lead moves, tabs, styles, tool libraries, post processor, gcode output, DXF, 3D view with toolpath display, configuration, undo/redo. P2 and P3 are planned after P1 is accepted.

Status: APPROVED 2026-10-07 (go; D1 yes, D2 yes, D3 ok). One git commit after each task.

Stack (accepted 2026-10-07): C# / .NET 10 (LTS, SDK 10.0.401 installed in `~/.dotnet`), Avalonia, OpenGL 3.3 via Silk.NET, Clipper2, xUnit. Pending in [platform-architecture.md](specs/design/platform-architecture.md): scripting (P3), STEP (P2).

## Working rules for every task

- Order: Implement, then Test (from the acceptance criteria of the Design document, not from the code), then at milestone end Specify (Implemented document, Design marks `[X]`, `specs/specs.md`, decision records for significant choices, `specs/project-context.md` if affected).
- Tests run with filtered output (`dotnet test > log 2>&1`, then tail/grep). Full suite and builds go to the `test-runner` agent. After 3 failed rounds, stop and report.
- `coder` agent only for mechanical multi-file edits under a full contract; reviewed diff after each delegation.
- Simplicity: smallest direct change per task; no abstractions, options, or layers beyond the specs.
- Deterministic output: sorted keys, invariant culture, fixed number formats ([product-overview.md](specs/design/product-overview.md)).
- Development status: no migration or compatibility code for the file format; file format changes are applied directly to test fixtures.
- Git: repository initialised; one commit after each task (user instruction 2026-10-07), message ends with the attribution lines of the session.
- Shell: `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1` before dotnet commands.

## Solution layout (proposed)

```
CamAll.sln
src/CamAll.Core   geometry, model, libraries, CAM generators, post processor, DXF (no UI dependency; namespaces per area)
src/CamAll.Cli    headless commands: post, check, dxf
src/CamAll.App    Avalonia UI, OpenGL view (created in T16)
tests/CamAll.Tests  xUnit, golden files under tests/golden/
```

One Core project (namespaces `Geometry`, `Model`, `Cam`, `Post`, `Io`) rather than many assemblies; split only if a reason appears.

## Decisions taken by the user (2026-10-07)

- D1 .NET SDK is not installed. Allow installing the SDK for the user only (`~/.dotnet`, official `dotnet-install` script, no sudo)? Internet and NuGet access are required.
- D2 Initialize a git repository (so each task can be a commit; commits only on request)?
- D3 Milestone order: engine first (headless, tested by scenarios) and UI after (M7), as below. Alternative: UI shell first.

## Milestones and tasks

Each task lists: specs, deliverable, verification. All verification is by automated tests unless marked manual.

### M0 Setup

| # | Task | Verification |
|---|------|--------------|
| T0 | Install SDK (D1); create solution, projects, xUnit, CI-free local scripts; add Clipper2 and verify licences | `dotnet build` and `dotnet test` run headless; licence list recorded |

### M1 Geometry, model, file

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T1 | Geometry primitives: point, vector, matrix (transform), bulge polyline, arc, bounding box, extrema | [product-overview](specs/design/product-overview.md) (conventions), [cad-entities](specs/design/cad-entities.md) | bulge = tan(sweep/4) cases, extremas of a circle (utilities-tools acceptance) |
| T2 | Document model: Drawing, Layers, entities (line, circle, arc, polyline, rectangle, point list, text, region), unique IDs, units, transform; value states Default/Auto/Value | [document-model](specs/design/document-model.md), [cad-entities](specs/design/cad-entities.md) | document-model acceptance criteria |
| T3 | Native `.camall` JSON: save/load, determinism, unknown-property preservation, backups `.b1..`; undo/redo command stack | [document-model](specs/design/document-model.md) | save/load/save byte-identical; backups; undo of layer delete |

### M2 2D operations and libraries

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T4 | 2D geometry ops over Clipper2: offset (with arcs refit by Arc Fit Tolerance), union/difference/intersection, region from nested shapes, join, explode, convert to polyline | [cad-editing](specs/design/cad-editing.md), [platform-architecture](specs/design/platform-architecture.md) | offsets and booleans within 1e-6; property tests (area, closedness) |
| T5 | Tool library, CAM style library, resolution chain Default/Auto/Value, cache and conflict detection, text storage with backups | [cam-styles-libraries](specs/design/cam-styles-libraries.md), [document-model](specs/design/document-model.md) | chain and library acceptance criteria |

### M3 Machining operations

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T6 | Machining, Part, MOP base model; common properties, stock, Primitive IDs, depth levels | [cam-operations-common](specs/design/cam-operations-common.md) | depth levels (-2,-4,-6; final increment), target depth clamping |
| T7 | Profile generator: inside/outside/on, direction, cut width, corner overcut, optimisation, rapids | [cam-operations-2d](specs/design/cam-operations-2d.md) | scenario 2 numbers (10 levels, hole radius 3) |
| T8 | Lead moves (spiral, tangent) and holding tabs (auto and manual), side profile deferred to P2 | [cam-toolpath-features](specs/design/cam-toolpath-features.md) | feature acceptance criteria |
| T9 | Pocket generator: offset fill, islands, stepover, finish stepover, roughing clearance, final depth increment | [cam-operations-2d](specs/design/cam-operations-2d.md) | scenario 1 (4 levels), scenario 3 island checks |
| T10 | Drill (canned G81/G82/G83, peck, spiral mill, custom script macros) and Engrave (2D and 3D lines) | [cam-operations-2d](specs/design/cam-operations-2d.md) | scenario 1 holes, scenario 5 depth |

### M4 V-Carve

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T11 | Skeleton (medial axis) spike: algorithm chosen with a prototype and measured on text outlines; decision record | [cam-operations-vcarve](specs/design/cam-operations-vcarve.md), [platform-architecture](specs/design/platform-architecture.md) | R equals distance to boundary within Tolerance; rectangle, ring, "O", "I" cases |
| T12 | V-Carve generator: depth from width, limits, flat areas, flat clearing, depth passes, ordering, Inlay Female/Male | [cam-operations-vcarve](specs/design/cam-operations-vcarve.md) | scenario 9 numbers |

Risk: T11 is the highest technical risk; if no robust algorithm is found in the timebox, report to the user before T12.

### M5 Post processor and gcode (headless end to end)

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T13 | Toolpath model to gcode: post processor file (`.campp`) parser, sections, code definitions, `$macro` language, numbering, arc centre modes, default posts (mm and inch), Machining options, Produce Gcode, Rebuild-before-post policy | [gcode-postprocessor](specs/design/gcode-postprocessor.md), [gcode-output](specs/design/gcode-output.md) | scenario 1 gcode golden file; arc centre modes; deterministic reruns |
| T14 | CLI: `camall post file.camall` produces gcode headless | [platform-architecture](specs/design/platform-architecture.md) | CLI run reproduces the golden file |

### M6 Import and export

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T15 | DXF import (lines, arcs, circles, polylines with bulge, text, points, blocks, layers) and AC1009 export with polyline conversions | [io-formats](specs/design/io-formats.md) | round trip within 1e-6; block rotation; skipped-entity message |

### M7 Application shell and 3D view

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T16 | Avalonia shell: layout, drawing tree, System tab, property grid with Basic/Advanced, message window, menus, toolbar, shortcuts, file open/save, recent state | [ui-workspace](specs/design/ui-workspace.md) | smoke test starts and opens a file; manual checklist from the spec |
| T17 | OpenGL viewport: entities, grid, axis, navigation (rotate modes, pan, zoom), planes, display toggles, toolpath rendering with filter, cut widths | [ui-viewport](specs/design/ui-viewport.md), [config-system](specs/design/config-system.md) | render smoke test; manual checklist |
| T18 | Selection (click, rectangle, tree sync), snapping (grid, points), prompts and drawing tools (polyline, circle, arc, rectangle, point list, text) | [ui-viewport](specs/design/ui-viewport.md), [cad-entities](specs/design/cad-entities.md) | picking tests on the model; manual checklist |

### M8 Interactive editing and system features

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T19 | Edit commands in the UI: move, rotate, resize, mirror, arrays, centring, align, offset, booleans, convert, polyline edit commands, clipboard, paste format | [cad-editing](specs/design/cad-editing.md), [document-model](specs/design/document-model.md) | command-level tests on the model; manual checklist |
| T20 | Configuration (Tools - Options), system folder and path macros, Tools menu (extremas, measure, reload posts, save settings), library management UI | [config-system](specs/design/config-system.md), [utilities-tools](specs/design/utilities-tools.md), [cam-styles-libraries](specs/design/cam-styles-libraries.md) | option persistence; folder creation on first start |

### M9 P1 acceptance

| # | Task | Specs | Verification |
|---|------|-------|--------------|
| T21 | Scenarios 1 to 5 and 9 end to end (headless with golden files; interactive run documented), cleanup of warnings, packaging script for Windows and Linux | [acceptance-scenarios](specs/design/acceptance-scenarios.md) | all P1 scenarios pass; documented manual run on Linux |
| T22 | Specify: Implemented documents per module, Design marks `[X]`, decision records, index and project-context update | `specs` skill | specs checks (links, keywords, sizes) |

After M9: plan P2 (3D, surfaces, bitmap, STEP, Gerber, side profile, calculator, printing) and P3 (lathe, scripting, nesting, NC file, rotary, translations) as separate plans.

Open item (found in T2): text-to-outline conversion needs a font engine (FreeType or SkiaSharp) and is not yet assigned to a task. Text entities have no extents until then. Needed by scenarios 3 to 5 and 9; decided by the assistant (user delegated the choice, 2026-10-07): SkiaSharp glyph paths (MIT, system fonts, already an Avalonia dependency), implemented as task T15b after DXF import; the text-based scenarios run at T21.

Open item (found in T4): Fillet, Intersection Points, Break At Intersections, Break at points and Remove overlaps ([cad-editing](specs/design/cad-editing.md)) are not in T4; they are added to T19 with the other edit commands. Splines have no evaluation yet (convert to nothing).

Open item (found in T5): shipped library content (`Standard-mm/in`, `Default-mm/in`) needs the MOP property names of T6 and is created at first start in T20. Style management by drag and drop, Paste format and Refresh/Reload are UI work (T20).

Open item (found in T6): the schema defaults of MOP properties (Clearance Plane 5, feedrates 400/200, Max Crossover Distance 0.2, ...) are proposals in mm; the spec gives none. Lead moves and tabs (composite properties) are added in T8, type-specific properties by the generator task that needs them.

Open item (found in T7): Corner Overcut (move into inside corners) is not implemented in the Profile generator; the spec gives no geometry rule. Proposed for T8 with the lead moves. Open polylines: Inside = left of travel, Outside = right (assumed; spec only says order picks the side). Optimisation Mode New and Legacy both order contours by nearest neighbour.

Open item (found in T8): Corner Overcut is still open (no geometry rule in the spec); proposed for T19 with the other edit/polish items. Inner/Outer Tab Scale (Machining options) are not needed: tabs are assigned per source shape, so a tab cannot land on the wrong side; the properties are added with the Machining gcode options in T13 and have no effect. Spiral lead in is replaced by a plunge (with a warning) when holding tabs are active and on open shapes; spiral lead out acts as None (warning). Tab drag/Add/Remove in the view are UI work (T19); Manual tabs are stored as `Mop.TabPoints`.

## Dependencies

T0 -> all. T1 -> T2 -> T3. T1 -> T4. T2 + T3 -> T5. T5 + T4 -> T6 -> T7 -> T8, T9, T10. T4 -> T11 -> T12 (needs T6). T7..T12 -> T13 -> T14. T3 -> T15. T3 -> T16 -> T17 -> T18 -> T19, T20. T14 + T18 -> T21 -> T22.

Milestones M3 to M5 can proceed without the UI; M6 is independent of M3 to M5.

## Progress

| # | Task | Status |
|---|------|--------|
| T0 | Setup | done |
| T1 | Geometry primitives | done |
| T2 | Document model | done |
| T3 | Native file, undo | done |
| T4 | 2D geometry ops | done |
| T5 | Libraries and styles | done |
| T6 | MOP base model | done |
| T7 | Profile | done (Corner Overcut not yet; see open item) |
| T8 | Lead moves and tabs | done |
| T9 | Pocket | done |
| T10 | Drill and Engrave | done |
| T11 | Skeleton spike | done (sampled Voronoi via Delaunator package, DP-simplified; works on rectangle, triangle, annulus, L, stadium, circle) |
| T12 | V-Carve | done |
| T13 | Post and gcode | done (Rebuild-before-post policy is applied by the app layer; Core always regenerates) |
| T14 | CLI | done |
| T15 | DXF | done (reader, AC1009 writer, NURBS spline evaluation) |
| T15b | Text outlines | done (SkiaSharp glyph paths via system fonts; TextOutline in Core) |
| T16 | UI shell | done |
| T17 | Viewport | done (custom Avalonia render, no OpenGL) |
| T18 | Selection, snapping, drawing tools | done |
| T19 | Edit commands UI | done |
| T20 | Config and Tools menu | done |
| T21 | P1 acceptance | done |
| T22 | Specify | done |

Source coverage matrix of the specification task: `plan-specs-archive.md`.

## UI redesign (before the rest of P2/P3)

Status: specs written 2026-10-08 ([ui-workspace](specs/design/ui-workspace.md) rewritten, [ui-theme](specs/design/ui-theme.md) new, theme overrides in [config-system](specs/design/config-system.md)). P2/P3 work is paused until U7 is done (user instruction 2026-10-08). Implementation needs a go on this section.

Scope: `src/CamAll.App` rebuilt around the new shell; Core changes only for the `Theme` option, nullable view colour overrides, and persisted panel state (`Options`). Rendering and picking logic of the viewport stay; only its colour source changes. Development status: the settings file format changes directly, no migration.

Verification for every U task: build, the full test suite (360+ tests stay green), Xvfb screenshots of each theme at 1280 x 820 and 1024 x 700, and a manual flow (draw rectangle, Profile, Generate, Produce gcode) through the new controls. Core changes get unit tests.

| # | Task | Specs | Deliverable | Verification |
|---|------|-------|-------------|--------------|
| U1 | Theme system | ui-theme (Themes, Semantic colour tokens), config-system (Theme, overrides) | `Options.Theme`, view colour options nullable (null = theme); three token dictionaries (Dark, Warm, Cool) and a theme service that swaps them at runtime and sets the base variant; viewport, message colours and grid read tokens; all colour literals in App removed | unit test: option round-trip and override resolution; contrast check of each token pair (test computing WCAG ratios); screenshots per theme |
| U2 | Control styles and icons | ui-theme (Control styling, Icons) | shared styles for all control kinds (states, radii, density, focus ring, splitters, typography); embedded icon set (path geometries, MDI Apache-2.0 notice) and an icon id on every command of the command table | screenshots of a style sample in each theme; every command has an icon (unit test over the command table) |
| U3 | Shell and command search | ui-workspace (Main window layout, Workspaces, Command search, Menus, Keyboard shortcuts) | custom title bar (app menu, undo/redo/save, document name, search field, theme switch); workspace tabs Design/Machining/Output with grouped labelled buttons and overflow; command catalogue regrouped by workspace; Ctrl+K search popup with ranking and recent commands; old menu bar and toolbar removed; Ctrl+N, Ctrl+K, Ctrl+1..3 | unit test of the search ranking/filter (pure function); shortcut table has no duplicates (test); screenshots at both sizes, overflow visible at 1024 |
| U4 | Panels and Inspector | ui-workspace (Browser, Libraries, Inspector, Status bar) | activity rail; Browser (icons, swatches, eye toggles, filter, drag reorder, rename); Libraries panel replacing the System tab; Inspector (header, search, collapsible sections, Value marker and reset, inherited-style hint, inline error, multi-selection common rows, help area); segmented status bar with snap and units toggles, zoom, busy indicator; panel widths/states persisted | unit tests for row filtering and multi-selection merge (Core PropertyRows); persistence round-trip; screenshots |
| U5 | View overlays and HUD | ui-workspace (Main window layout 5, Command interaction model), ui-viewport | floating drawing palette, view controls (fit, planes, perspective, grid, axis, toolpaths, stock), command HUD with prompt, coordinate field, Finish/Cancel; typing coordinates directly into the view | manual: polyline closed by C, by first point, Enter; Esc during rotate; HUD only while a command runs |
| U6 | Messages, notifications, dialogs | ui-workspace (Messages and notifications), ui-theme (Dialogs, Ergonomics rules) | Messages panel (icons, filter, copy, clear), toasts, rail badge; common dialog frame applied to every dialog; Enter/Esc rules; focus returns to the view | manual: generation error shows toast and badge; every dialog checked in each theme |
| U7 | Acceptance and specify | ui-workspace, ui-theme acceptance | ergonomics pass (scenario 1 with default window, keyboard-only navigation), cleanup; Implemented doc `ui-shell.md` replacing the layout part of `ui-config-app.md`, Design marks, decision record (theme tokens, workspaces), index, project-context | specs checks; full tests; screenshot set |

Dependencies: U1 -> U2 -> U3 -> U4 -> U5 -> U6 -> U7. One commit per task.

Progress:

| # | Task | Status |
|---|------|--------|
| U1 | Theme system | done (committed) |
| U2 | Control styles and icons | done (committed) |
| U3 | Shell and command search | done (committed) |
| U4 | Panels and Inspector | done (committed) |
| U5 | View overlays and HUD | done (committed) |
| U6 | Messages, notifications, dialogs | done (committed) |
| U7 | Acceptance and specify | done (committed) |

### U1 to U2 design notes

- Core: `Theme` enum (Dark, Warm, Cool) and `Options.Theme`; the view colour options (`ViewBackgroundColor`, `ViewTextColor`, `GridColor`, `SelectColor`, `CutWidthColor`, `DefaultStockColor`, `ToolpathLineColor`, `ToolpathArcColor`, `ToolpathRapidColor`) become `Rgb?` (null = colour of the active theme); the options rows show an empty value for null.
- Core: `Palette` = token name to `Rgb` for each theme (token list in [ui-theme](specs/design/ui-theme.md)), so the contrast test and the override resolution run in Core. App: a theme service converts the palette to Avalonia resources (brushes) and swaps them at runtime; controls reference them with `DynamicResource`.
- Values: Dark = charcoal surfaces, blue accent; Warm = sand/paper surfaces, amber-terracotta accent; Cool = blue-grey surfaces, teal accent. The view background stays dark in all three, tinted per theme (Dark near-black, Warm deep umber, Cool deep blue-slate). Exact values are chosen in U1 and must pass the contrast test.
- Icons (U2): Material Design Icons path data in one static class keyed by icon id; the command table gets an icon id per command.

## Backlog after U7 (P2 remainder, P3)

Delivered in P2 so far (committed, not yet documented in `specs/implemented/`): surface entity, mesh import (STL, 3DS, RAW/text) and STL export, wireframe view, 3D Profile (waterline and scanline roughing/finishing, bounding box/outline boundary, margin, gradient threshold, ball nose), surface commands (extrude, fill, slice, silhouette, invert, edges, project), bitmap-to-surface, heightmap generator, Side Profile for Profile MOP (slope, convex and concave radius).

Known gaps of the delivered P2 part (to be closed or recorded as limits in `specs/implemented/` at the P2 Specify task):
- Surface view is wireframe only (no shaded view, no backface culling option effect).
- 3DS transform matrices are ignored; Fill ignores holes.
- 3D Profile: ShapeOutline boundary treated as the bounding box; BullNose treated as flat; no Back face, Mold, Clip Area, boundary taper, Selected Shapes boundary, arc fitting, or additive mode.
- Profile: Adjust Cut Width unsupported (warning).
- Earlier P1 items still open: tab dragging in the view, Pocket collision detection, Inner/Outer Tab Scale, Corner Overcut, toolpath filter extras and direction/tab/start markers.

P2 remainder, in this order:
- P2-1 [done] Bitmap entity: BitmapEntity, BitmapTrace (pixel outlines, Douglas-Peucker for Smoothing instead of a spline fit), relative path via Workspace.InsertBitmap/Save, Draw - Bitmap command, image drawn in the viewport. Gaps for P2-7: vectorization runs on the UI thread without progress/cancel; Smoothing is a simplified polyline, not a spline.
- P2-2 [done] 3D Profile extras: Back Face (Flip Axis, Zero Z), Mold, Clip Area (tool-centre rectangle). Left for P2-7 gaps: Selected Shapes boundary, Boundary Taper, Bull Nose corner radius (spec defines none), true ShapeOutline for waterline.
- P2-3 [done] Shaded surface view: Options `View3DWireframe` (false) and `BackfaceCulling` (true); ViewportControl fills surface triangles back to front, shade = |normal . view|, culled when the normal faces away; wireframe keeps the edge drawing. Selected surface uses the selection colour. Test: Core `SurfaceShading` helper (facing and level) in CamAll.Core/Cam or Session.
- P2-4 [done] Gerber and Excellon import. Core `Io/GerberFiles` (RS-274X: units, FS, apertures C/R/O/P, D01-D03, G01/G02/G03 with G75, G36/G37 regions, LPD/LPC; Excellon: METRIC/INCH, tool diameters, X/Y hits, fixed-width or decimal coordinates) returns a Drawing: one layer per Gerber file, drill hits as one point list per tool. Options: Gerber - Flatten, Subtract Layers, Union Layers, Union Traces (Clipper via Shapes2D). A trace stays a centre-line polyline only when all four options are off; otherwise it becomes its outline. Macro apertures and G74 are skipped with a warning; Excellon slots and zero-suppression variants are not read. App: File - Import Gerber... (multi-select), Import group button. Tests: Core GerberFilesTests.
- P2-5 [done] STEP import, pure C# (no OpenCascade). Core `Io/StepFiles`: parses entities; ADVANCED_FACE on PLANE, CYLINDRICAL_SURFACE, CONICAL_SURFACE are triangulated in (u,v) (ear clipping with hole bridges; curved triangles bisected to the chord step), one SurfaceEntity per shell; circle edges sampled to Option STEP Resolution (drawing units, default 0.05); file length unit converted. Other surfaces (sphere, torus, B-spline...) are skipped with a warning; assembly placements and wire geometry are not read. `MeshFiles` dispatches .stp/.step, so Open and Draw - Surface - Insert accept STEP. Tests: Core StepFilesTests.
- P2-6 [done] Speeds and feeds calculator and printing. Core `Cam/SpeedsFeeds` (five formulas, metric mm/min and m/min, imperial in/min and ft/min; `Initial` takes diameter, feed, spindle speed from the MOP and flutes/tooth load from the library tool); App `SpeedsFeedsDialog`, MOP context menu "Speeds and feeds...". Printing: Core `Io/PrintPdf` writes a one-page A4 PDF (top view, visible layers, layer colour and pen width, fit to margins, never enlarged, optional border); Options group Print (colour mode, border, four margins, orientation, line width scale); File - Print (Ctrl+P) writes a temp PDF and opens it in the system viewer, which prints. Gaps for P2-7: no in-app print preview/zoom/scale menu, no Printer Units/Setup, A4 only, no colour inversion against the screen background. Tests: SpeedsFeedsTests, PrintPdfTests.
- P2-7 [done] Specify: Implemented documents cad-surface-bitmap, cam-3d-profile, io-p2-formats, utilities-speeds-feeds; Design marks; decision record; index; project-context. Gaps recorded in those documents. Draw surface from text file is not built.

P3 (each task: design check in specs/design, code, tests, commit; compact between tasks):
- P3-1 [done] NC file back-plot (Core NcInterpreter, NcFileGenerator, ToolpathGeometry, Toolpath.VerbatimText; Open of .nc/.ngc/.txt/.tap/.gcode; gaps in implemented/cam-ncfile-backplot.md): gcode interpreter in Core, NC File MOP, toolpath to geometry (cam-ncfile-backplot.md).
- P3-2 [done] Nesting (Core Nesting, NestPlacement, producer expansion, outlines; gaps in implemented/cam-nesting.md): grid, iso-grid, manual, point-list copies of a Part's MOPs (cam-nesting.md).
- P3-3 [done] Lathe turning MOP (Core LatheGenerator, post ToMachine, Lathe post; gaps in implemented/cam-operations-lathe.md).
- P3-4 [done] Rotary: post wrapping of an axis (gcode-postprocessor.md).
- P3-5 [done] Scripting: C# script entity via Roslyn, drawing/layer scripts, Script commands (gaps in implemented/cad-scripting.md).
- P3-6 [done] Plugins: .NET assemblies with menu commands (MOP types not delivered).
- P3-7 [done] User-remappable shortcuts via shortcuts.json (no in-app editor).
- P3-8 [done] Localisation: Language option, translations/<Language>.json (English text as key), applied to command and menu titles (download command not delivered).
- P3-9 Specify: done (Implemented docs, Design marks, index, project-context already reflect P3-1..P3-8).

### U3 notes (deviations, for the U7 report)
- Header is a row inside the window (native decorations kept), not a custom-drawn title bar.
- Overflow collapses whole groups, not single buttons. Active workspace persistence is left to U4 with the panel state.
- Search has no synonym list (title and workspace path only). Shortcut uniqueness is enforced at start-up by Def() (throws), not by a unit test, because the command table is private to MainWindow.
- Digit shortcuts are declared as Ctrl+D1..D3 (Avalonia parses "Ctrl+2" as a different key); shown as Ctrl+1..3.
- The application menu still carries Edit and View submenus until U4/U5 move them to the Inspector/view controls; units combo sits in the header until the U4 status bar.

### U4 notes (deviations, for the U7 report)
- Libraries tree keeps its plain nodes (no icons); Materials and Machine Definitions are empty reserved nodes.
- Browser shows the layer swatch and an eye toggle (layers, Parts, MOPs); the tree filter keeps matching nodes with their parents.
- Inspector: Value marker is an accent-coloured row name plus a reset button; inherited-style hint is muted text "from <source>". Multi-selection merge edits each object as its own undo step.
- Status bar: busy indicator shows while a debounced regeneration is pending (generation itself is synchronous). Zoom percentage is refreshed on cursor move and status updates.
- Panel layout uses Resized (not SizeChanged); Inspector, then side panel, hide when the view would drop below 480 px (stored state unchanged).
- Messages panel: see U6 notes; the rail badge counts unread errors/warnings.

### U5 notes (deviations, for the U7 report)
- Overlays live in MainWindow.Overlays.cs: palette (9 draw tools, left edge), view controls (fit, XY/XZ/YZ, perspective, grid, axis, toolpaths, stock; top right), HUD (prompt text, coordinate field, Finish, Cancel; bottom centre, visible only while a tool runs). Overlay buttons are not focusable so the view keeps focus.
- The prompt box moved out of the status bar; typing digits/sign/@ while a tool runs focuses the HUD field.
- view.toolpaths and view.perspective got distinct icons (were duplicates of polyline and stock).

### U6 notes (deviations, for the U7 report)
- MainWindow.Messages.cs: Messages panel (severity toggles, Copy, Clear, icon + time + wrapped text per message), toasts lower right of the view (warning closes after 6 s, error stays until closed; max 4; click opens the panel at the message and resets a hiding filter). Toasts and badge cover errors and warnings only.
- Dialogs.Frame/Dialogs.Btn: one frame (optional description, 16 px padding, buttons bottom right, primary rightmost, Enter = primary except in multi-line fields, Esc = cancel). Applied to Choose (first label = primary), Ask, Resize, Align, Transform, Options. Toolpath filter and text dialogs use Ask; gcode editor is not a dialog window in the current UI.
- Bug fixed on the way: opening an invalid drawing file crashed the app (FileFormatException not caught in OpenPath).
- Under Xvfb without a window manager the dialog does not get keyboard focus; Enter/Esc verified after `xdotool windowfocus`.
