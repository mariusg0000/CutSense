# Specifications

Progress legend (Design): `[ ]` defined, `[P]` pending a named decision or dependency, `[~]` partial or in progress, `[X]` implemented, verified, and documented, `[C]` canceled.

## Project Context

- [project-context.md](project-context.md) — Injected orientation: purpose, operating model, source authority, project map.

## Design

### Acceptance

- [~] [acceptance-scenarios.md](design/acceptance-scenarios.md) — Nine end-to-end jobs from drawing to gcode with checkable depths, counts, and outputs.
  Keywords: acceptance, scenarios, stepper, plate, pocket, island, heightmap, waterline, back-face, vcarve

### Cad

- [~] [cad-editing.md](design/cad-editing.md) — Commands that change or derive geometry: transforms, arrays, offsets, booleans, fillets, and polyline and point-list editing.
  Keywords: editing, move, rotate, mirror, array, offset, boolean, fillet, explode, transform
- [~] [cad-entities.md](design/cad-entities.md) — Drawable entity types, their properties, mouse drawing, and helper commands that generate derived geometry.
  Keywords: entities, polyline, circle, arc, spline, text, region, point-list, bulge, generators
- [~] [cad-scripting.md](design/cad-scripting.md) — Script entity, script runtime contract, modules, animation, toolkit generators, and plugins.
  Keywords: scripting, script, runtime, plugin, toolkit, animation, modules, sandbox, extension, menu
- [~] [cad-surface-bitmap.md](design/cad-surface-bitmap.md) — Triangle-mesh surfaces, their creation and editing commands, bitmap entities, vectorization, and heightmaps.
  Keywords: surface, mesh, bitmap, heightmap, extrude, slice, silhouette, vectorize, normals, projection

### Cam

- [~] [cam-ncfile-backplot.md](design/cam-ncfile-backplot.md) — NC File operation that includes and displays external gcode and converts its toolpaths to geometry.
  Keywords: ncfile, backplot, gcode, interpreter, toolpath, geometry, import, arcs, distance, inclusion
- [X] [cam-simulator.md](design/cam-simulator.md) — Material removal simulation on a 2.5D heightmap with OpenGL view, camera control and animated playback.
  Keywords: simulator, heightmap, stock, opengl, camera, playback, gcode, tool, removal, rotation
- [~] [cam-nesting.md](design/cam-nesting.md) — Repeating a Part's operations at grid, iso-grid, manual, or point-list positions with output ordering and rotary use.
  Keywords: nesting, grid, iso-grid, manual, point-list, spacing, order, copies, rotary, tooling
- [~] [cam-operations-2d.md](design/cam-operations-2d.md) — Profile, Pocket, Drill, and Engrave operations with their applicability matrix and specific behaviours.
  Keywords: profile, pocket, drill, engrave, islands, stepover, spiral, peck, depth, finishing
- [~] [cam-operations-3d.md](design/cam-operations-3d.md) — 3D Profile operation for surfaces: waterline and scanline methods, back face, molds, boundaries, additive mode.
  Keywords: three-dimensional, waterline, scanline, roughing, finishing, back-face, mold, boundary, tabs, resolution
- [~] [cam-operations-common.md](design/cam-operations-common.md) — Machining operations in general: types, source assignment, shared properties, and the Part object.
  Keywords: operations, parts, properties, primitive-ids, stock, depths, feedrates, clearance, tool, optimisation
- [~] [cam-operations-lathe.md](design/cam-operations-lathe.md) — Turning operation: profile lines, lathe-specific properties, stock and origin conventions, post and tool needs.
  Keywords: lathe, turning, radius, diameter, facing, roughing, finishing, stock, spindle, post-processor
- [~] [cam-operations-vcarve.md](design/cam-operations-vcarve.md) — V-Carve operation: depth from shape width with a V cutter, Simple and Advanced modes, flat areas, depth passes, and inlay.
  Keywords: vcarve, skeleton, medial-axis, vee-angle, flat-areas, inlay, simple, advanced, lettering, depth-limit
- [X] [cam-parameters-presets.md](design/cam-parameters-presets.md) — Presets instead of styles, two value states, tool chosen from the library, V-Carve flat clearing tool, and the MOP Inspector.
  Keywords: preset, inherited, own-value, tool-library, inspector, mop, flat-clearing, segmented, placeholder, parameters
- [~] [cam-styles-libraries.md](design/cam-styles-libraries.md) — CAM styles with inheritance, style and tool libraries, tool properties, naming macros, and management.
  Keywords: styles, libraries, tools, inheritance, defaults, resolution, naming, macros, materials, cache
- [ ] [cam-toolpath-features.md](design/cam-toolpath-features.md) — Lead in and out moves, holding tabs, tab scales, and side profiles.
  Keywords: lead-in, lead-out, spiral, tangent, holding-tabs, bridges, scale, slope, convex, concave

### Config

- [~] [config-system.md](design/config-system.md) — Global configuration options with defaults, persistence, and the system folder with path macros.
  Keywords: configuration, options, defaults, system-folder, display, grid, colors, snapping, backups, tolerances

### Document

- [~] [document-model.md](design/document-model.md) — Drawing tree, units, identifiers, value states, templates, native file, backups, clipboard, and undo.
  Keywords: document, layers, units, identifiers, value-states, templates, native-file, undo, clipboard, backups

### Gcode

- [~] [gcode-output.md](design/gcode-output.md) — From toolpaths to gcode files: Produce Gcode, rebuild policy, Machining options, editing, diagnostics.
  Keywords: gcode, output, machining, rebuild, arc-center, plunge, velocity, headers, destination, diagnostics
- [~] [gcode-postprocessor.md](design/gcode-postprocessor.md) — User-configurable post processor: sections, macros, line numbering, rotary wrapping, and post-build hook.
  Keywords: post-processor, macros, sections, line-numbers, rotary, wrap, codes, header, footer, controller

### Io

- [~] [io-formats.md](design/io-formats.md) — File types opened and exported, dispatch by extension, DXF, meshes, STEP, Gerber, bitmaps, and encoding.
  Keywords: import, export, dxf, stl, step, gerber, dispatch, drag-drop, encoding, formats

### Platform

- [X] [platform-agent-mcp.md](design/platform-agent-mcp.md) — Live agent access through an MCP server in the application: tools, change-detection diff, stable IDs, gcode exclusion, Agent panel.
  Keywords: agent, mcp, llm, tools, diff, snapshot, live, interruption, libraries, gcode-exclusion
- [P] [platform-architecture.md](design/platform-architecture.md) — Proposed layers, technology options, formats, scripting host, threading, rendering, and packaging.
  Keywords: architecture, layers, toolkit, geometry-kernel, json, scripting-host, threading, rendering, packaging, testing

### Product

- [ ] [product-overview.md](design/product-overview.md) — Purpose, scope, phases, global conventions, glossary, and resolved reference inconsistencies.
  Keywords: product, scope, phases, conventions, glossary, units, originality, determinism, equivalent, inconsistencies

### Ui

- [X] [ui-stages.md](design/ui-stages.md) — Stage-based window redesign: fixed stage navigation, stage bar with customizable toolbox, Project and Properties panels, shared Preview & Export result.
  Keywords: stages, stagebar, toolbox, hud, properties, project, preview, export, revision, lock
- [X] [ui-theme.md](design/ui-theme.md) — Themes Dark, Warm and Cool, semantic colour tokens, control styling, icons, dialogs, and ergonomics rules.
  Keywords: theme, dark, warm, cool, tokens, contrast, styling, icons, dialogs, ergonomics
- [~] [ui-viewport.md](design/ui-viewport.md) — 3D view: navigation, selection, snapping, grid, display toggles, toolpath rendering, filter, printing.
  Keywords: viewport, rotate, pan, zoom, planes, selection, snapping, toolpaths, filter, printing
- [~] [ui-workspace.md](design/ui-workspace.md) — Main window shell (layout parts superseded by ui-stages), command search, panels, Inspector, status bar, messages, and shortcuts.
  Keywords: workspace, shell, workspaces, search, browser, inspector, menus, messages, shortcuts, layout

### Utilities

- [~] [utilities-tools.md](design/utilities-tools.md) — Tools menu commands, extrema report, measuring, simulator hook, and the speeds and feeds calculator.
  Keywords: utilities, tools-menu, extremas, measure, simulator, speeds, feeds, calculator, rpm, associations

## Implemented

### Cad

- [cad-drawing-editing.md](implemented/cad-drawing-editing.md) — Drawing entities, mouse tools, edit commands, text outlines, and point list generators delivered in P1.
  Keywords: cad, entities, drawing, editing, text, skiasharp, clipper, point-list, offset, transform
- [cad-scripting.md](implemented/cad-scripting.md) — C# script entity, drawing and layer scripts, composition, Script commands, plugin menu commands, error reporting.
  Keywords: scripting, csharp, roslyn, entity, composition, errors, execute, explode, commands, sandbox
- [cad-surface-bitmap.md](implemented/cad-surface-bitmap.md) — Surface entity, surface commands, bitmap entity with vectorization, shaded surface view.
  Keywords: surface, mesh, bitmap, heightmap, extrude, slice, silhouette, vectorize, shading, culling

### Cam

- [cam-3d-profile.md](implemented/cam-3d-profile.md) — 3D Profile MOP: waterline and scanline methods, back face, mold, clip area, with gaps.
  Keywords: three-dimensional, waterline, scanline, heightfield, back-face, mold, clip, roughing, finishing, side-profile
- [cam-operations-lathe.md](implemented/cam-operations-lathe.md) — Lathe MOP: roughing and following cut, lead moves, Lathe post with radius or diameter X.
  Keywords: lathe, turning, roughing, finishing, radius, diameter, post, stock, lead, experimental
- [cam-nesting.md](implemented/cam-nesting.md) — Nesting of a Part's MOPs: grid, iso-grid, manual and point-list copies, gcode order, outlines.
  Keywords: nesting, grid, iso-grid, manual, point-list, spacing, order, copies, outlines, rotary
- [cam-ncfile-backplot.md](implemented/cam-ncfile-backplot.md) — NC File MOP: gcode interpreter, verbatim output, Toolpath To Geometry, with gaps.
  Keywords: gcode, backplot, interpreter, arcs, verbatim, polyline, bulge, nc-file, toolpath, geometry
- [cam-p1-operations.md](implemented/cam-p1-operations.md) — Profile, Pocket, Drill, Engrave, V-Carve, parameter resolution, presets, and tool libraries, with known gaps.
  Keywords: cam, profile, pocket, drill, engrave, vcarve, presets, tools, depth, toolpath
- [cam-simulator.md](implemented/cam-simulator.md) — Simulation view of Preview & Export: heightmap material removal from gcode, OpenGL view, camera, playback, with gaps.
  Keywords: simulator, heightmap, stock, opengl, camera, playback, gcode, tool, removal, rapids

### Document

- [document-session.md](implemented/document-session.md) — Document model, JSON file, Workspace session, undo, tree commands, MOP clipboard, DXF exchange, entity visibility, and groups.
  Keywords: document, session, workspace, undo, json, layers, groups, visibility, dxf, tree

### Gcode

- [gcode-output.md](implemented/gcode-output.md) — Post processor and gcode production for MOPs, Parts, and the whole machining.
  Keywords: gcode, post, processor, macros, output, tools, canned, deterministic, backup, destination

### Io

- [io-p2-formats.md](implemented/io-p2-formats.md) — STEP, Gerber and Excellon import and PDF printing with their limits.
  Keywords: step, gerber, excellon, import, print, pdf, triangulation, apertures, clipper, resolution

### Platform

- [platform-agent-mcp.md](implemented/platform-agent-mcp.md) — Delivered MCP agent server: pipeline, result kinds, tools, limits, gcode exclusion and Agent panel.
  Keywords: agent, mcp, tools, diff, snapshot, interruption, limits, blocked, panel, history

### Ui

- [ui-config-app.md](implemented/ui-config-app.md) — Viewport behaviour, drawing tools, options, and packaging of the Avalonia app (layout superseded by ui-shell).
  Keywords: ui, avalonia, viewport, drawing, tools, options, settings, system-folder, packaging, tree
- [ui-shell.md](implemented/ui-shell.md) — Delivered main window: stages, stage bar and toolbox, Project and Properties panels, Preview & Export, command search, HUD, messages, dialogs, themes.
  Keywords: shell, workspaces, search, panels, inspector, overlays, toasts, dialogs, themes, tokens

### Utilities

- [utilities-speeds-feeds.md](implemented/utilities-speeds-feeds.md) — Speeds and feeds calculator dialog and formulas.
  Keywords: speeds, feeds, calculator, rpm, tooth-loading, surface-speed, flutes, diameter, metric, imperial

## Decisions

- [decisions/](decisions/) — Significant architectural choices recorded after implementation (viewport rendering, text outlines, DXF version, options storage, shell, STEP and printing).
