# Specifications

Progress legend: `[X]` implemented, `[ ]` planned, `[~]` partial, `[P]` postponed.

## acceptance

- [~] [acceptance/acceptance.md](acceptance/acceptance.md) — End-to-end scenarios covering complete jobs from drawing to gcode with concrete inputs and observable results.
  Keywords: acceptance, scenarios, end-to-end, drawing, gcode, pocket, profile, drill, vcarve, determinism

## cad

- [~] [cad/editing.md](cad/editing.md) — Commands that change or derive geometry including transforms, arrays, offsets, booleans, fillets, and polyline editing.
  Keywords: editing, move, rotate, mirror, array, offset, boolean, fillet, transform, polyline
- [~] [cad/entities.md](cad/entities.md) — Drawable entity types with their properties, mouse drawing gestures, and helper commands that generate derived geometry.
  Keywords: entities, polyline, circle, arc, spline, text, region, point-list, groups, visibility
- [~] [cad/scripting.md](cad/scripting.md) — The script entity and runtime contract, composition and menu commands, plus plugin menu commands from .NET assemblies.
  Keywords: scripting, script-entity, runtime, roslyn, composition, plugins, menu-commands, execution, errors, toolkit
- [~] [cad/surface-bitmap.md](cad/surface-bitmap.md) — Triangle-mesh surface entities and their commands, bitmap entities with vectorization, and the heightmap generator.
  Keywords: surface, mesh, bitmap, heightmap, extrude, slice, silhouette, vectorize, shading, generator

## cam

- [~] [cam/backplot.md](cam/backplot.md) — NC File operation that includes external gcode in the output, displays its toolpaths, and converts them to geometry.
  Keywords: ncfile, backplot, gcode, interpreter, toolpath, geometry, import, arcs, inclusion, conversion
- [~] [cam/nesting.md](cam/nesting.md) — Repeating all operations of a Part at grid, iso-grid, manual, or point-list positions with output ordering and rotary use.
  Keywords: nesting, grid, iso-grid, manual, point-list, spacing, order, copies, rotary, placement
- [~] [cam/operations-2d.md](cam/operations-2d.md) — Profile, Pocket, Drill, and Engrave operations with their applicability, properties, and generator behavior.
  Keywords: profile, pocket, drill, engrave, islands, stepover, spiral, peck, depth, finishing
- [~] [cam/operations-3d.md](cam/operations-3d.md) — 3D Profile operation for surfaces with waterline and scanline methods, back face, molds, boundaries, and clip area.
  Keywords: waterline, scanline, surface, roughing, finishing, back-face, mold, boundary, clip-area, heightfield
- [~] [cam/operations-common.md](cam/operations-common.md) — The shared machining operation model covering types, source assignment, shared properties, Parts, and generation.
  Keywords: operations, mop, parts, sources, properties, tool, depths, feedrates, clearance, generation
- [~] [cam/operations-lathe.md](cam/operations-lathe.md) — Experimental lathe turning operation machining open profile lines by roughing passes and a following cut.
  Keywords: lathe, turning, roughing, finishing, radius, diameter, stock, spindle, profile, experimental
- [~] [cam/operations-vcarve.md](cam/operations-vcarve.md) — V-Carve operation deriving depth from shape width with a V cutter, in Simple and Advanced modes with inlay support.
  Keywords: vcarve, skeleton, medial-axis, vee-angle, flat-areas, inlay, simple, advanced, lettering, depth
- [~] [cam/parameters-presets.md](cam/parameters-presets.md) — MOP parameter resolution through presets and two value states, tool selected from the library, and the MOP Inspector.
  Keywords: presets, parameters, resolution, inherited, own-value, tool-library, inspector, mop, flat-clearing, cache
- [~] [cam/simulator.md](cam/simulator.md) — Material removal simulation on a 2.5D heightmap from generated gcode with OpenGL view and animated playback.
  Keywords: simulator, heightmap, stock, opengl, camera, playback, gcode, removal, shading, animation
- [~] [cam/styles-libraries.md](cam/styles-libraries.md) — Tool libraries with tool properties, naming and storage, shared library files, and the resolved-value cache stored in drawings.
  Keywords: tools, libraries, storage, naming, properties, presets, cache, resolution, backups, conflicts
- [~] [cam/toolpath-features.md](cam/toolpath-features.md) — Lead in and out moves, holding tabs, and side profiles that modify Profile and Pocket toolpaths.
  Keywords: lead-in, lead-out, spiral, tangent, holding-tabs, bridges, side-profile, scale, slope, toolpath

## config

- [~] [config/config.md](config/config.md) — Global configuration options with defaults, settings persistence, and the system folder holding shared libraries.
  Keywords: configuration, options, settings, persistence, system-folder, defaults, display, grid, snapping, tolerances

## document

- [~] [document/document.md](document/document.md) — The drawing document and session model covering layers, units, identifiers, native file, undo, clipboard, and templates.
  Keywords: document, drawing, layers, units, identifiers, native-file, session, undo, clipboard, templates

## gcode

- [~] [gcode/output.md](gcode/output.md) — Producing gcode files from enabled Parts and operations with destination resolution, atomic writes, backups, and diagnostics.
  Keywords: gcode, output, destination, filename, production, rebuild, diagnostics, backups, headers, machining
- [~] [gcode/postprocessor.md](gcode/postprocessor.md) — The macro-based post processor defining sections, options, number formatting, line numbering, and rotary wrapping.
  Keywords: postprocessor, macros, sections, options, formatting, line-numbers, rotary, wrapping, modal, codes

## io

- [~] [io/io.md](io/io.md) — Import and export by file dispatch covering DXF, meshes, STEP, Gerber, bitmaps, gcode, encoding, and PDF printing.
  Keywords: import, export, dxf, stl, step, gerber, dispatch, encoding, printing, formats

## platform

- [X] [platform/agent-mcp.md](platform/agent-mcp.md) — Built-in MCP server letting an external agent read and edit the open document live without ever writing gcode.
  Keywords: agent, mcp, llm, tools, diff, snapshot, live, loopback, interruption, libraries
- [~] [platform/architecture.md](platform/architecture.md) — Decided technology stack, layering, native formats, scripting and plugin interfaces, rendering, and packaging.
  Keywords: architecture, layers, stack, dotnet, avalonia, formats, scripting, plugins, rendering, packaging

## product

- [ ] [product/product.md](product/product.md) — Product purpose, scope, delivery phases, global conventions, and glossary binding all other specifications.
  Keywords: product, scope, phases, conventions, glossary, coordinates, units, determinism, originality

## ui

- [~] [ui/stages.md](ui/stages.md) — Fixed three-stage window layout with stage bar, customizable toolbox, Project and Properties panels, and shared preview.
  Keywords: stages, stagebar, toolbox, panels, properties, preview, export, lock, regeneration, layout
- [~] [ui/theme.md](ui/theme.md) — Dark, Warm, and Cool themes defined by one semantic token set with shared control styling, icons, and dialogs.
  Keywords: theme, dark, warm, cool, tokens, palette, contrast, styling, icons, dialogs
- [~] [ui/viewport.md](ui/viewport.md) — The custom Avalonia drawing view covering camera navigation, picking, snapping, grid display, and toolpath rendering.
  Keywords: viewport, camera, rotate, pan, zoom, picking, snapping, grid, toolpaths, display
- [~] [ui/workspace.md](ui/workspace.md) — Surviving shell behavior within the stages covering menus, command search, Project tree, Inspector, status bar, and shortcuts.
  Keywords: workspace, shell, menus, command-search, project-tree, inspector, status-bar, messages, shortcuts, localization

## utilities

- [~] [utilities/utilities.md](utilities/utilities.md) — Tools menu commands including measuring and extrema reporting, plus the speeds and feeds calculator.
  Keywords: utilities, tools-menu, measure, extremas, speeds, feeds, calculator, rpm, flutes, diameter
