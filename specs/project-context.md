# Project: CutSense

Project Status: development

## Project and User Directives and Rules (Mandatory)

- No project-specific directives are recorded. The user's global rules apply (plan approval before state changes, task classification, simplicity, English for code and documentation, chat in the user's language).

## Overview

- CutSense is an independent CAD/CAM application that turns 2D/3D geometry into CNC gcode, with its own name, file format, and UI design.
- Capabilities specified: 2D drawing and editing, 2.5D machining (profile, pocket, drill, engrave, V-carve with inlay), 3D surface machining, lathe turning, tool and preset libraries, a macro-based post processor, nesting, gcode back-plotting, import/export (DXF, STL, 3DS, RAW, STEP, Gerber, gcode), scripting and plugins.
- Current state: P1 (2D core), the redesigned UI shell and P2 (surfaces, bitmap, 3D Profile, STEP, Gerber, print, speeds and feeds calculator) are implemented in C# (`src/`) and tested; NC File back-plot and nesting and the (experimental) lathe MOP are implemented; rotary post wrapping is implemented; a material removal simulator (2.5D heightmap from gcode, OpenGL Sim tab) is implemented; C# scripting (script entity) is implemented; plugins (menu commands from .NET assemblies) are implemented; an optional MCP server (off by default, loopback) lets an external LLM agent edit the open document live (never writes gcode).

## Operating Model

- Document hierarchy: Drawing -> Layers -> Entities, and Drawing -> Machining -> Parts -> Machining Operations (MOPs). MOPs reference entities by ID.
- Flow: draw or import geometry -> create MOPs -> generate toolpaths (visual inspection) -> post processor formats gcode.
- MOP parameters resolve through a chain: own Value > the MOP's preset > Auto (computed) > schema default. The tool comes from the library (`ToolNumber`). Resolved defaults are cached in the file.
- System-wide libraries (presets, tools, post processors, templates, settings) live in a system folder, separate from drawing files.
- Features are phased: P1 2D core, P2 3D/mesh/bitmap, P3 lathe, scripting, plugins, nesting, rotary.

## Source Authority

- Desired behavior: `specs/design/`. Delivered behavior (P1, P2) and known gaps: `specs/implemented/`. Design marks `[~]` mean part delivered.
- Specifications are CutSense's own, written in original wording.
- Technology: C# / .NET 10, Avalonia 12 chosen by the user on 2026-10-07; scripts are C# via Roslyn (CAD viewport is Avalonia custom drawing; only the simulator view uses OpenGL); other architecture items (geometry libraries, scripting language, formats) remain proposals marked pending in `specs/design/platform-architecture.md`.

## Project Map

- `specs/specs.md`: on-demand index of Design, Implemented, and Decisions (not injected).
- `specs/design/`: functional specifications by module (product, ui, document, cad, cam, gcode, io, config, utilities, acceptance, platform).
- `specs/implemented/`: delivered behavior by module; `specs/decisions/`: decision records.
- `src/CutSense.Core` (logic, no UI), `src/CutSense.App` (Avalonia UI: three stages Design / Machining / Preview & Export, stage bar with customizable toolbox, Project and Properties panels, shared gcode preview, Dark/Warm/Cool theme tokens, Ctrl+K command search), `src/CutSense.Cli`, `tests/CutSense.Tests`, `publish.sh` (packaging).
- `active_task.md`, `plan.md`: working context for the current multi-session task, including the source coverage matrix.

