# Platform and architecture

WHAT: Technical architecture for CutSense: layers and components, the decided technology stack, native file and library formats, scripting and plugin interfaces, threading, rendering, packaging, and testing, insofar as they are decided or still open.
HOW: A layered design keeps the geometry and CAM engine free of UI code so it can be tested headless, scripted, and run from the command line. The engines and document model form a library driven by the UI, by scripts, by the agent server, and by a headless command-line tool (`cutsense post file.cts`) used for tests and batch posting.

## Scope

Technology choices that all phases depend on, and boundaries between components. Not a detailed class design; detailed behaviour lives in the sibling specifications ([document](../document/document.md), [configuration](../config/config.md), and the CAD, CAM, gcode, io and UI specifications).

## Requirements

### [X] Implementation language and UI toolkit stack

C# on .NET 10, Avalonia 12 for the UI, with the engines isolated behind a library API. The solution contains the app, Core library, CLI, and tests, and builds and runs on Windows and Linux from one codebase. Avalonia has no property grid; the custom property grid is part of the UI specification.
Sources: `src/CutSense.App/CutSense.App.csproj` (`Avalonia`), `src/CutSense.App/CutSense.App.csproj` (`TargetFramework`), `src/CutSense.Core/CutSense.Core.csproj` (`TargetFramework`), `src/CutSense.Cli/CutSense.Cli.csproj` (`TargetFramework`), `CutSense.slnx` (`CutSense.Core`)

### [X] Layering and components

Five layers with one-way dependencies, top to bottom: (1) UI: main window, tree views, property grid, 3D view, dialogs, message window. (2) Application services: commands with undo and redo, selection, clipboard, configuration, file open and save dispatch. (3) Document model: drawing, layers, entities, machining, parts, MOPs, styles, libraries, value-state resolution. (4) Engines: geometry kernel, toolpath generators per MOP type, post processor and gcode writer. (5) Platform: rendering back-end, file system, threads, scripting host, plugin loader. Delivered as projects: the Avalonia app and the CLI depend on the Core library; Core carries no UI dependency and contains the document model, engines, session services, scripting host, plugin loader and agent tools. A headless test can load a document file, generate toolpaths, post, and compare gcode without a display; the CLI posts a saved file without the UI.
Rationale: a single-process, UI-bound design would make long calculations block the UI; layering meets the non-functional expectations and makes end-to-end scenarios automatable.
Sources: `src/CutSense.App/CutSense.App.csproj` (`ProjectReference`), `src/CutSense.Cli/CutSense.Cli.csproj` (`ProjectReference`), `src/CutSense.Cli/Program.cs` (`Cli`), `src/CutSense.Cli/Program.cs` (`Run`)

### [X] Geometry kernel

2D polygon offset and booleans use Clipper2 (robust, integer-based; arc segments are flattened and re-fitted with the configured Arc Fit Tolerance). Two-dimensional shape operations are implemented in Core on top of it. The medial axis (skeleton) of polygons with holes, needed for V-Carve, is an own implementation in Core. Text glyph outlines and bitmap handling in Core use SkiaSharp.
Rationale: 2D offsetting is the main source of defects in CAM programs; a proven library for polygon operations avoids a long tail of robustness bugs, at the cost of flattening arcs.
Sources: `src/CutSense.Core/CutSense.Core.csproj` (`Clipper2`), `src/CutSense.Core/Geometry/Shapes2D.cs` (`Shapes2D`), `src/CutSense.Core/Geometry/Skeleton.cs` (`Skeleton`)

### [X] Native file and library formats

JSON (UTF-8) for document files, libraries, and configuration, with a formatVersion, stable key order, and fixed number formatting so files diff cleanly and saves are deterministic: two saves of an unchanged drawing are byte-identical, and properties this version does not know survive a round trip. A newer major format version is rejected. Post processors are a plain-text sectioned format (`.campp` extension, section headings with code definitions), because their content is multi-line text that JSON would obscure; post processor behaviour itself lives in the gcode specification.
Sources: `src/CutSense.Core/Io/DrawingFile.cs` (`DrawingFile`), `src/CutSense.Core/Io/LibraryFiles.cs` (`formatVersion`), `src/CutSense.Core/Post/PostFiles.cs` (`Extension`)

### [X] Scripting host

Scripts are C# run by Roslyn in process, through the scripting package referenced by Core. Script execution is sunk in Core (`ScriptRunner`); detailed script contracts live in the CAD scripting specification.
Sources: `src/CutSense.Core/CutSense.Core.csproj` (`Microsoft.CodeAnalysis.CSharp.Scripting`), `src/CutSense.Core/Scripting/ScriptRunner.cs` (`ScriptRunner`), `src/CutSense.Core/Scripting/ScriptRunner.cs` (`CSharpScript`)

### [X] Plugin interface

Plugins are .NET assemblies implementing `IPlugin`, loaded from the plugins folder of the system folder: public classes with a parameterless constructor, registered once at start. A plugin adds menu commands only so far; plugin MOP types and importers are not supported. A plugin that fails to load or register is reported and skipped; the application goes on, and plugin code runs only between undoable commands so a crashing plugin cannot corrupt the document.
Sources: `src/CutSense.Core/Plugins/Plugins.cs` (`IPlugin`), `src/CutSense.Core/Plugins/Plugins.cs` (`PluginLoader`)

### [X] Rendering back-end

The CAD viewport is CPU-drawn through Avalonia drawing primitives with no GPU back-end; scene geometry is batched and rebuilt only when camera, document revision, selection or display options change, while interaction logic beyond pure input routing lives in Core. Only the material-removal simulator view uses OpenGL, through an Avalonia OpenGL control. Selection and snapping use geometry queries on the model via the Core camera projection, not picking from the framebuffer, so they are independent of the back-end.
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`), `src/CutSense.App/SimulatorView.cs` (`SimulatorView`), `src/CutSense.App/SimulatorView.cs` (`OpenGlControlBase`)

### [X] Packaging

Self-contained single-folder builds for linux-x64 and win-x64 are published into dist by the checked-in publish script. x86-64 only; ARM is not required.
Sources: `publish.sh` (`linux-x64`), `publish.sh` (`win-x64`)

### [P] Threading and responsiveness

Description: Toolpath generation and long file operations run on worker threads (count from the Worker Threads setting in [configuration](../config/config.md)), report progress, and are cancellable; the UI thread only reads immutable snapshots of toolpaths. Results are independent of thread count and scheduling. The document model is accessed by commands on the UI thread only; generators work on copies of the entities they need. Agent calls follow the same rule (see [agent access](agent-mcp.md)).
Acceptance: starting a long 3D generation and then moving the view keeps the UI responsive; cancelling stops within one second; generation with 1 and 8 workers gives identical toolpaths.
Rationale: background generation is evidenced in code, but the worker-count setting, progress/cancellation timing, and thread-count independence are not confirmed from the allowed sources, so this stays pending a named decision/verification.

### [P] Testing strategy

Description: Unit tests for geometry and generators from the contracts in the specifications; golden-file tests for gcode from the [acceptance](../acceptance/acceptance.md) scenarios; property-based tests for offsets, booleans, and skeletons (areas, closedness, depth equals distance to the boundary over tan of the half angle); UI smoke tests only for start-up and file open. Tests run headless in CI on both operating systems.
Acceptance: CI runs the whole suite on Windows and Linux with no display.
Rationale: a headless xunit test project exists, but CI on both systems, golden files, and property-based tests are not confirmed from the allowed sources.

### [P] Licensing

Description: Licensing of the project and of third-party libraries is not yet decided. Library versions and licences are checked before they are fixed; each licence must be compatible with distribution.
Acceptance: the dependency list is documented and each licence is compatible with distribution.
Rationale: no licensing decision is present in the inputs.

## Constraints

- No network access except the optional version check and the translation download. This is a policy spanning components, implemented by no single source file.
- Fonts come from the system; no bundled fonts. This is a packaging policy implemented by no single source file.
- Windows 10 or later and mainstream Linux distributions (x86-64) are the target operating systems; macOS is not excluded and is decided later. File association registration and system-folder location follow platform conventions in their own specifications.
