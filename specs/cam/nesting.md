# CAM nesting

WHAT: Nesting repeats all MOPs of a Part at several positions on machine table: Grid, Iso Grid, Manual, Point List, with gcode output order setting and rotary use.
HOW: Nesting composite property of Part: [operations-common.md](operations-common.md). Toolpaths generated once for original, replicated translated at each nest position; gcode contains every copy in full, no subroutines.

## Scope

- Applies to whole Part, never individual MOPs. Placement feature, not auto-packing algorithm.
- NC File MOPs not translated in nested output: [backplot.md](backplot.md).

## Constraints

- Nest offsets added to original toolpath positions. Offsets not tied to Machining Origin cross in editor.
- Copy extent computed from cutting moves of generated, enabled MOPs of Part.
- Empty nest result falls back to original alone at offset (0,0).

## Requirements

### [X] Nesting property on Part
Composite settings, persisted in drawing file: Nest Method None, Grid, Iso Grid, Manual, Point List; Rows, Columns; Nest Spacing, gap between outermost toolpaths of neighbouring copies; Grid Order, eight direction combinations; Grid Alternate; Point List ID; Nest GCode Order; Nesting Items, manual copy offsets in machining order.
Sources: `src/CutSense.Core/Model/Nesting.cs` (`Nesting`); `src/CutSense.Core/Session/PropertyRows.cs` (`NestingRows`); `src/CutSense.Core/Io/MachiningJson.cs` (`MachiningJson`)

### [X] Grid and Iso Grid placement
Grid pitch is toolpath extent plus Spacing, so Spacing is gap between outermost toolpaths; disabling MOPs changes extent and spacing after regeneration. Original included at offset (0,0). Iso Grid shifts every second line by half pitch along first direction. Grid Alternate reverses first direction on every other line instead of rapid back to line start.
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`); `src/CutSense.Core/Model/Nesting.cs` (`GridOrder`)

### [X] Nest copy outlines in top view
Show Nests in top view draws dotted outline in cut-width colour and red triangle at centre of each copy, for all nested Parts. Judging gaps aided by cut widths display: [../ui/viewport.md](../ui/viewport.md).
Sources: `src/CutSense.App/ViewportControl.cs` (`AddNests`)

### [X] Manual nesting by Nesting Items
Manual method outputs only Nesting Items offsets, in list order, edited as `x,y` text in Advanced rows. Original not output unless listed.
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`); `src/CutSense.Core/Session/PropertyRows.cs` (`NestingRows`)

### [ ] Manual positioning by dragging copies
Description: Dragging red triangle of copy in view moves copy and switches Nest Method to Manual. Moving original copy moves only its display marker; only nested copies output. Nesting Item editor has Add and Delete buttons, up/down order arrows, X and Y fields.
Acceptance: After dragging copy 3, editor shows new coordinates and Nest Method is Manual.

### [X] Point-list nesting and Nest To Point List
Point List method outputs one copy per point of referenced point list, point coordinates as offsets of part origin; original not output unless listed as (0,0) offset. One point list shared across Parts aligns copies at identical positions even when toolpath extents differ. Part context command Nest to point list creates point list entity from current nest offsets, for assignment to other Parts. Point-list data entry: [../cad/entities.md](../cad/entities.md).
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`); `src/CutSense.Core/Session/Workspace.cs` (`NestToPointList`); `src/CutSense.Core/Session/Workspace.cs` (`NestLayout`); `src/CutSense.App/MainWindow.Tree.cs` (`NestToPointList`)

### [X] GCode order for nested copies
Auto: consecutive MOPs with same tool number output at every copy as one group, then next group; minimises tool changes, post writes tool change only on tool change. Nest Each MOP: each MOP at every nest location before next MOP. All MOPs Per Copy: all MOPs at one location before next location.
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`); `src/CutSense.Core/Model/Nesting.cs` (`NestGcodeOrder`); `src/CutSense.Core/Post/GcodeProducer.cs` (`GcodeProducer`)

### [X] NC File MOPs in nested output
Verbatim NC File text cannot be translated: output once, at its place in chosen order.
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`)

### [X] Rotary use
Same machining repeated at angles about rotary 4th axis: point list with one (0,0,0) point per copy as nest points, rotation gcode block in Custom MOP Footer of last MOP of Part, written for every copy, e.g. retract, relative mode, rotate 360/copies degrees, absolute mode. NC File MOP can hold rotation code as alternative: [backplot.md](backplot.md). Result visible only in controller simulation, not CutSense view.
Sources: `src/CutSense.Core/Cam/NestPlacement.cs` (`NestPlacement`); `src/CutSense.Core/Post/GcodeProducer.cs` (`GcodeProducer`)

### [X] Statistics and time for single copy
Machining time estimate in message window computed from single generated toolpath per MOP; nesting applied only in gcode producer, copies not counted.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`Statistics`); `src/CutSense.Core/Post/GcodeProducer.cs` (`GcodeProducer`)
