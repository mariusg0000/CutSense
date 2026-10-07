# Project: CamAll

Project Status: development

## Project and User Directives and Rules (Mandatory)

- No project-specific directives are recorded. The user's global rules apply (plan approval before state changes, task classification, simplicity, English for code and documentation, chat in the user's language).

## Overview

- CamAll is an independent CAD/CAM application that turns 2D/3D geometry into CNC gcode, with its own name, file format, and UI design.
- Capabilities specified: 2D drawing and editing, 2.5D machining (profile, pocket, drill, engrave, V-carve with inlay), 3D surface machining, lathe turning, tool and style libraries, a macro-based post processor, nesting, gcode back-plotting, import/export (DXF, STL, 3DS, RAW, STEP, Gerber, gcode), scripting and plugins.
- Current state: specification phase only. No code exists.

## Operating Model

- Document hierarchy: Drawing -> Layers -> Entities, and Drawing -> Machining -> Parts -> Machining Operations (MOPs). MOPs reference entities by ID.
- Flow: draw or import geometry -> create MOPs -> generate toolpaths (visual inspection) -> post processor formats gcode.
- MOP parameters resolve through a chain: explicit Value > CAM Style (operation, then part, then machining, then default style) > Auto (computed). Resolved defaults are cached in the file.
- System-wide libraries (styles, tools, post processors, templates, settings) live in a system folder, separate from drawing files.
- Features are phased: P1 2D core, P2 3D/mesh/bitmap, P3 lathe, scripting, plugins, nesting, rotary.

## Source Authority

- Desired behavior: `specs/design/`. Nothing is implemented, so `specs/implemented/` is empty.
- Specifications are CutSense's own, written in original wording.
- Technology: C# / .NET 8+, Avalonia UI, OpenGL (Silk.NET) chosen by the user on 2026-10-07; other architecture items (geometry libraries, scripting language, formats) remain proposals marked pending in `specs/design/platform-architecture.md`.

## Project Map

- `specs/specs.md`: on-demand index of Design, Implemented, and Decisions (not injected).
- `specs/design/`: functional specifications by module (product, ui, document, cad, cam, gcode, io, config, utilities, acceptance, platform).
- `specs/decisions/`: decision records (empty until implementation is documented).
- `active_task.md`, `plan.md`: working context for the current multi-session task, including the source coverage matrix.

