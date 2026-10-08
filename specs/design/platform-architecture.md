# Platform and architecture proposal

WHAT: Proposes the technical architecture for CamAll: layers and components, the technology options with a recommendation for each, file and library formats, scripting and plugin interfaces, threading, and rendering. Everything here is a proposal pending the user's decision; the functional documents do not depend on a particular choice except where they link here.
HOW: A layered design keeps the geometry and CAM engine free of UI code so it can be tested headless, scripted, and run from the command line. Options are compared briefly; one is recommended per topic. After the user decides, the choices are recorded in `specs/decisions/` once implemented, and this document is updated.

## Scope

Technology choices that all phases depend on, and the boundaries between components. Not a detailed class design. Requirements here are all pending a decision, shown as `[P]`.

Approval (document scope): proposal only; neither the choices nor implementation are approved.

## Requirements

### [P] Layering and components

**Description:** Five layers with one-way dependencies, top to bottom:
1. **UI:** main window, tree views, property grid, 3D view, dialogs, message window ([ui-workspace.md](ui-workspace.md), [ui-viewport.md](ui-viewport.md)).
2. **Application services:** commands with undo and redo, selection, clipboard, configuration, file open and save dispatch ([io-formats.md](io-formats.md), [config-system.md](config-system.md)).
3. **Document model:** drawing, layers, entities, machining, parts, MOPs, styles, libraries, value-state resolution ([document-model.md](document-model.md), [cam-styles-libraries.md](cam-styles-libraries.md)).
4. **Engines:** geometry kernel (curves, offsets, booleans, meshes), toolpath generators per MOP type, post processor and gcode writer ([cam-operations-common.md](cam-operations-common.md), [gcode-postprocessor.md](gcode-postprocessor.md)).
5. **Platform:** rendering back-end, file system, threads, scripting host, plugin loader.

The engines and the document model form a library with no UI dependency, driven by the UI, by scripts ([cad-scripting.md](cad-scripting.md)), and by a command-line tool (`camall --post file.camall`) used for tests and batch posting.

**Acceptance:** a headless test can load a `.camall` file, generate toolpaths, post, and compare the gcode with a golden file without a display.

**Rationale:** a single-process, UI-bound design would make long calculations block the UI; the layering is the cheapest way to meet the non-functional expectations in [product-overview.md](product-overview.md) and to make every acceptance scenario ([acceptance-scenarios.md](acceptance-scenarios.md)) automatable.

### [ ] Implementation language and UI toolkit

**Description:** Options:
- **A. C# / .NET with a cross-platform UI (Avalonia) and OpenGL via Silk.NET:** same language family as the reference product's ecosystem, good tooling, garbage-collected, solid cross-platform story. Scripting through an embedded .NET scripting engine is natural.
- **B. C++ with Qt 6:** best raw performance and mature 3D and property-grid widgets, hardest to build and maintain; a geometry kernel with OCCT and Clipper2 is natively available.
- **C. Rust with a native UI crate:** safe and fast, but immature property-grid and 3D widget ecosystem; highest risk for P1 UI scope.
- **D. Python with Qt (PySide6):** quickest to build, but performance of toolpath generation and meshes is weak without native extensions.

**Decision:** option **A**, recommended by the assistant and accepted by the user on 2026-10-07: C# on .NET 8 or later, Avalonia for the UI, OpenGL 3.3 core through Silk.NET for the 3D view (inside an Avalonia GL control), with the engines isolated behind a library API so a hot path can move to native code later. Option B (C++ with Qt 6) is the fallback if prototype measurements show the 3D toolpath generators are too slow. Avalonia has no property grid; a custom one is part of the P1 UI work ([ui-workspace.md](ui-workspace.md)). Versions and licences of the libraries are checked before they are fixed.

**Acceptance:** the chosen stack builds and runs on Windows and Linux from one code base, with a first-start window, tree, property grid, and 3D view in the first milestone.

### [P] Geometry kernel

**Description:** Needs: polyline and arc offset with mitre and arc joins, polygon booleans (union, intersection, difference, exclusive-or), mesh slicing and silhouettes, tessellation of splines and fonts, and the **medial axis (skeleton)** of polygons with holes for V-Carve ([cam-operations-vcarve.md](cam-operations-vcarve.md)), which Clipper2 does not provide (own implementation, for example from the Voronoi diagram of the boundary segments, with the flattening Tolerance of the MOP). Options: own implementation, or libraries: Clipper2 for 2D polygons (robust, integer-based; arc segments are flattened and re-fitted with the Arc Fit Tolerance of [config-system.md](config-system.md)), a mesh library for slicing, FreeType for glyph outlines, OpenCascade for STEP (P2; large dependency, loaded only when a STEP file is opened). Recommendation: Clipper2 for 2D offset and booleans in P1 with an own arc-preserving offset for profiles and pockets ([cam-operations-2d.md](cam-operations-2d.md)); own mesh code for slicing in P2; OpenCascade only for STEP.

**Acceptance:** offset and boolean results of the scenarios in [acceptance-scenarios.md](acceptance-scenarios.md) agree with the stated numbers within 1e-6 drawing units; the dependency list is documented and each licence is compatible with distribution.

**Rationale:** 2D offsetting is the main source of defects in CAM programs; using a proven library for polygon operations avoids a long tail of robustness bugs, at the cost of flattening arcs.

### [P] Native file and library formats

**Description:** Proposal: JSON (UTF-8) for `.camall`, libraries, and configuration, with a `formatVersion`, stable key order, and fixed number formatting so files diff cleanly and saves are deterministic ([document-model.md](document-model.md)). Post processors are a plain-text sectioned format `.campp` (`[Section]` headings with code definitions, macros as written in [gcode-postprocessor.md](gcode-postprocessor.md)), because their content is multi-line text that JSON would obscure. Alternatives: XML (verbose), TOML or YAML (weaker tooling), a binary format (not human-readable; rejected by [document-model.md](document-model.md)). Large mesh data may be stored in a sidecar or inline base64 chunk; the choice is made when the first surface is implemented.

**Acceptance:** a `.camall` file round trips through load and save byte-identically; unknown properties survive a round trip.

### [P] Scripting language and plugin interface

**Description:** Scripting ([cad-scripting.md](cad-scripting.md), P3): Python is recommended for its familiarity in the CAD and CNC community; with option A, IronPython or an out-of-process CPython bridge; with option B, an embedded CPython. Alternative: Lua (small, fast, easy to sandbox). Plugins: a documented API in the implementation language, loaded from the plugins folder as shared libraries or assemblies, with a version check at load; a plugin can add menu items, MOP types, and entity types. A crashing plugin must not corrupt the document: plugin code runs only between undoable commands. Sandbox: scripts get file access only through the API and may be disabled in the configuration.

**Decision (2026-10-08):** scripts are C# run by Roslyn in process ([decision](../decisions/2026-10-08-2200-cad-scripting-csharp-roslyn-in-process-entity-composition.md)); plugins are .NET assemblies implementing `IPlugin` (menu commands only so far).

**Acceptance:** a sample script and a sample plugin from the P3 acceptance criteria load, run, and appear in menus; disabling scripting removes the Script menu.

### [P] Threading and responsiveness

**Description:** Toolpath generation and long file operations run on worker threads (count from **Worker Threads**, [config-system.md](config-system.md)), report progress, and are cancellable; the UI thread only reads immutable snapshots of toolpaths. Results must be independent of thread count and scheduling. The document model is accessed by commands on the UI thread only; generators work on copies of the entities they need. Agent calls arriving through the MCP server follow the same rule ([platform-agent-mcp.md](platform-agent-mcp.md)).

**Acceptance:** starting a long 3D generation and then moving the view keeps the UI responsive; cancelling stops within one second; generation with 1 and 8 workers gives identical toolpaths.

### [P] Rendering back-end

**Description:** A scene graph of vertex buffers for entities, meshes, toolpaths, grid, and stock, drawn in orthographic or perspective projection ([config-system.md](config-system.md)). Options: OpenGL 3.3 core (broadest support, recommended), Vulkan (more work, no benefit here), a software rasteriser as the safe mode (selectable, forced with Shift at start, for broken drivers). Selection and snapping use geometry queries on the model, not picking from the framebuffer, so they are independent of the back-end. Line widths, dashes, and the cut width shading are implemented in shaders.

**Acceptance:** the same scene renders in accelerated and software modes with identical geometry; picking an entity works in both.

### [P] Operating systems and packaging

**Description:** Windows 10 or later and mainstream Linux distributions (x86-64) in P1; macOS not excluded and decided later; ARM not required. Packaging: a portable archive and an installer per platform; file association registration on Windows ([utilities-tools.md](utilities-tools.md)); system folder location per platform conventions ([config-system.md](config-system.md)). Fonts come from the system. No network access except the optional version check and the translation download.

**Acceptance:** a clean machine of each target OS installs, starts, opens an example file, and produces gcode without extra runtime installation beyond the documented list.

### [P] Testing strategy

**Description:** Unit tests for geometry and generators from the contracts in the design documents; golden-file tests for gcode from [acceptance-scenarios.md](acceptance-scenarios.md); property-based tests for offsets, booleans, and skeletons (areas, closedness, depth equals distance to the boundary over tan of the half angle); UI smoke tests only for start-up and file open. Tests run headless in CI on both operating systems.

**Acceptance:** CI runs the whole suite on Windows and Linux with no display.

## Open Questions

- The user chooses language and toolkit (A to D), geometry libraries, and scripting language; until then every item above is a proposal.
- Licensing of the project and of third-party libraries is not yet decided.
