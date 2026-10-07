# Archive: plan of the specification task (completed 2026-10-07)

Objective: complete, phased functional specs (see active_task.md). Specs are in `specs/design/`.

## Spec files (write order) and progress

| # | File | Status |
|---|------|--------|
| 1 | product-overview.md | done |
| 2 | document-model.md | done |
| 3 | ui-workspace.md | done |
| 4 | ui-viewport.md | done |
| 5 | cad-entities.md | done |
| 6 | cad-editing.md | done |
| 7 | cad-surface-bitmap.md | done |
| 8 | cad-scripting.md | done |
| 9 | cam-operations-common.md | done |
| 10 | cam-operations-2d.md | done |
| 11 | cam-operations-3d.md | done |
| 12 | cam-operations-lathe.md | done |
| 13 | cam-toolpath-features.md | done |
| 14 | cam-styles-libraries.md | done |
| 15 | cam-nesting.md | done |
| 16 | cam-ncfile-backplot.md | done |
| 17 | gcode-output.md | done |
| 18 | gcode-postprocessor.md | done |
| 19 | io-formats.md | done |
| 20 | config-system.md | done |
| 21 | utilities-tools.md | done |
| 22 | acceptance-scenarios.md | done |
| 23 | platform-architecture.md | done |
| 24 | specs.md index, final checks | done |
| 25 | cam-operations-vcarve.md (added 2026-10-07, user go) + updates to product-overview, cam-operations-common/2d, ui-workspace, cam-styles-libraries, acceptance-scenarios, platform-architecture, specs.md, project-context.md | done |

## Source coverage matrix (source page -> spec file)

| Source page | Spec file |
|-------------|-----------|
| index, contents, appendix | product-overview |
| basics (index) | ui-workspace |
| user-interface | ui-workspace |
| basics-drawing-and-system | ui-workspace, document-model |
| basics-rotating-and-panning | ui-viewport |
| basics-selecting-objects | ui-viewport |
| toolpaths-and-gcode | cam-operations-common, utilities-tools (time estimate) |
| drawing-units | document-model |
| file-menu | io-formats, ui-viewport (print) |
| view-menu | ui-viewport |
| tools-menu | utilities-tools, config-system |
| simple-example | acceptance-scenarios |
| keyboard-shortcuts | ui-workspace |
| cam/index, cam/basics | cam-operations-common |
| cam/profile, pocket, drill, engrave | cam-operations-2d |
| cam/3d | cam-operations-3d |
| cam/lathe | cam-operations-lathe |
| cam/creating-gcode, machining-options, gcode-editor | gcode-output |
| cam/part | cam-operations-common |
| cam/cam-style, tool-libraries | cam-styles-libraries |
| cam/lead-moves, holding-tabs, side-profile | cam-toolpath-features |
| cam/post-processor | gcode-postprocessor |
| cam/nesting | cam-nesting |
| cam/back-plotting | cam-ncfile-backplot |
| cam/speeds-and-feeds | utilities-tools |
| cad/index, entities | cad-entities |
| cad/script-object | cad-scripting |
| cad/bitmap | cad-surface-bitmap |
| cad/layers | document-model |
| cad/transformations, operations, edit-polyline, edit-point-lists | cad-editing |
| cad/edit-surface, draw-surface | cad-surface-bitmap |
| cad/region-fill | cam-toolpath-features (fill patterns), cad-editing |
| tutorials/* (8 pages) | acceptance-scenarios |
| automation | cad-scripting (plugins) |
| configuration | config-system |
| whats-new | product-overview, io-formats, gcode-postprocessor (rotary), cad-editing |

## Doc inconsistencies to list in product-overview (Open Questions)
- Region conversion shortcut: Ctrl+I (shortcut table) vs Ctrl+R (entities page); Ctrl+R is also Rotate.
- Speeds and feeds example reports 238.74 "m/min"; correct unit is mm/min.
- Machining Options page mentions rapids between MOPs not displayed ("next release").
- Arc Center Absolute/Incremental post sections both described as "Absolute".
- Lathe: Roughing/Finishing described as "currently only 3D and Lathe".
- Drill "Depth Increment" only meaningful for spiral milling.
- Tools-menu lists options (Download latest translations) without describing.
- Entities page says Ctrl+click toggles; Selected Entity Focus config mentions ALT+TAB, whats-new says CTRL+TAB.
- Post processor `$stock_z` described as "minus Z of lower left corner".
