# UI viewport

WHAT: Defines the 3D drawing view: navigation, selection, snapping, grid, display toggles, toolpath rendering, toolpath filter, and printing.
HOW: One 3D scene shows entities, stock, toolpaths and helper markers; the default orientation looks down onto the XY plane. Interaction rules here apply to all commands in [ui-workspace.md](ui-workspace.md).

## Scope

Rendering of document content and the mouse and keyboard rules of the view. Display colours come from the view tokens of the active theme ([ui-theme.md](ui-theme.md)) unless overridden in [config-system.md](config-system.md), which also holds the grid settings. The floating view controls and the command HUD are placed by [ui-workspace.md](ui-workspace.md). Rendering back-end choice is in [platform-architecture.md](platform-architecture.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [ui-config-app.md](../implemented/ui-config-app.md)

## Requirements

### [ ] Rotate, pan, zoom, reset

**Description:** (P1)
- **Rotate:** by default, hold Alt and drag with the left button. Rotation Mode setting alternatives: left plus middle button (hold middle, drag with left), left plus right button (hold right, drag with left). The middle or right button may be released during the drag.
- **Pan:** drag with the middle button, or press the cursor keys.
- **Zoom:** mouse wheel zooms toward the cursor position; numpad +/-, Page Up/Down also zoom.
- **Reset orientation:** Alt+double click (or middle held plus double left click in Left+Middle mode, right held in Left+Right mode), Home key, or View - Reset (reset to XY plane and zoom to fit).
- **Zoom To Fit:** frames all objects on visible layers without changing orientation.
- **Zoom Actual Size:** shows objects at approximately real size, considering display scale.
- **Projection:** orthographic (default) or perspective, with a focal length scale setting (smaller = stronger perspective).
- **Freehand rotate of objects:** Shift plus the rotate gesture rotates the selected objects about the origin without angle snapping (for artistic placement of 3D models). (P2)

**Acceptance:** the view orientation can be restored to XY with one gesture; zooming keeps the point under the cursor fixed.

### [X] Free View mode

**Description:** A toggle (ViewTools button, Ctrl+K command, F key) switches the viewport, in the CAD and the CAM workspace alike, to Free View: left drag orbits freely, middle drag or Shift+left drag pans, the wheel zooms toward the cursor. Selection, drawing and editing gestures are disabled while it is on; the Rotation Mode gesture is unchanged outside it. Leaving Free View keeps the rotated orientation (Home or View - Reset restores XY).

**Acceptance:** with Free View on, a plain left drag rotates the view and selects nothing; with it off the previous gestures apply.

**Approval:** approved 2026-10-08.

**Implemented:** [ui-shell.md](../implemented/ui-shell.md)

**Rationale:** the default rotation needs Alt (or a second button) held, which is awkward for inspecting 3D toolpaths and models; the Sim tab already orbits with a plain left drag.

### [ ] Standard view planes

**Description:** (P1) View - XY (top, default), XZ (front), YZ (side) plane switches. Only the XY plane accepts drawing input with the mouse in P1.

**Acceptance:** in the XZ view, Z levels of the cutting passes are visible as horizontal lines; drawing tools are disabled outside XY.

### [ ] Selection

**Description:** (P1)
- Click selects the topmost entity under the cursor within a pixel tolerance; clicking empty space clears the selection.
- Ctrl+click adds an entity to, or removes it from, the selection.
- Dragging a rectangle selects entities lying entirely inside it.
- Ctrl+A selects all visible, unlocked entities; Shift+Ctrl+A all entities in the active layer.
- Selection can also be done in the tree; both are synchronized.
- Delete removes selected entities.
- Hidden or locked layers' entities cannot be picked.
- Selected entities are drawn in the selection colour with bold lines; unselected entities may be faded by a configurable percentage while a selection or command is active; selected 3D meshes use the selection colour when the setting is on.
- Select Drawing Objects mode for a MOP (see [cam-operations-common.md](cam-operations-common.md)): the MOP's entities are pre-selected in red; Ctrl+click edits; Enter or middle click applies; Esc reverts.

**Acceptance:** a rectangle that only partly covers an entity does not select it.

### [ ] Snapping

**Description:** (P1) Snap to grid (minor grid units, Ctrl+G or View menu) and snap to object (control points, circle centres, arc ends, intersection points, mesh vertices in P2, locked-layer entities included). Snap to object also applies to bitmaps only while their vectors are shown. While rotating with grid snapping active, the angle snaps to multiples of 30 and 45 degrees; during mirror, Shift restricts the line to 0, 30, 45, 60, 90 degrees in each quadrant. A snap marker shows the current snap target.

**Acceptance:** a rectangle corner drawn near a point list point snaps exactly with snap to object on and grid snap off.

### [ ] Grid and axis

**Description:** (P1) Show/hide grid and axes by toolbar or menu. The grid has two independent settings, one for inch drawings and one for metric: units, minimum and maximum corners of the visible grid, major scale (default proposed 10 mm and 1 inch) and minor scale (default proposed 1 mm and 1/16 inch), colour. Axis lines are red (X) and green (Y) at the origin, blue (Z) in 3D views.

**Acceptance:** with metric defaults, Shift+arrow moves 1 mm and Shift+Ctrl+arrow moves 10 mm.

### [ ] Display toggles

**Description:** (P1 unless stated) The following are view options and are stored per drawing where drawing-level (see [document-model.md](document-model.md)):
- Show toolpaths, cut widths, stock, nests (P3), rapids, direction arrows, grid, axis.
- Anti-alias on/off.
- Wireframe/shaded for 3D meshes (P2).
- Back-face culling for meshes (P2): faces whose normal points away from the viewer are not drawn (configurable).
- Window opacity 0 to 100% to trace over reference windows behind the application.
- Arc display resolution (degrees per segment), spline curve steps, and text-to-polyline tolerance affect only display and not geometry operations, except where noted in [cad-entities.md](cad-entities.md).

**Acceptance:** toggling Show stock hides the stock block but not the entities.

### [ ] Toolpath rendering

**Description:** (P1)
- Toolpaths show the tool centre path in 3D. Straight feed moves and arc moves have separate colours; rapids are dotted lines in the rapid colour; a small arrow at each toolpath start shows direction.
- Rapids between MOPs, and between toolpaths within a MOP, are displayed.
- **Cut widths:** a translucent region of the width of the tool along each toolpath, in the cut-width colour. Used to spot uncut stock. Valid in the unrotated top view; rotated views may show it approximately.
- MOP start point is shown as a small red circle (draggable); the machining origin as a red X (draggable).
- Holding tab rectangles are shown for the selected Profile (see [cam-toolpath-features.md](cam-toolpath-features.md)); a tab that cannot be applied is crossed with a red X until the next regeneration.
- Nest outlines show a dotted outline with a red triangle at the centre of each copy (P3).
- Toolpath Visibility All/Selected Only applies.

**Acceptance:** with Show Cut Widths on, an inside corner not reachable by the tool radius appears unshaded.

### [ ] Toolpath view filter

**Description:** (P1) A floating window (Ctrl+F) that stays open while the view is manipulated:
- **Toolpath index** checkbox and number: show toolpaths in order of execution up to the given index; the current index is highlighted, earlier ones drawn in the "cut" colour, later ones hidden.
- **Z depth index** checkbox and number: show toolpaths by Z level; all toolpaths on the same level appear together. With both options, filtering by index applies down to the maximum depth given.
- Options: show/hide cut toolpaths; use a highlight colour for the current toolpath (else normal colours).
- Each colour has an editable colour, line width, and alpha.
- Follows Toolpath Visibility (All or Selected Only).

**Acceptance:** setting the toolpath index to 7 shows seven toolpaths with the seventh highlighted.

### [ ] Printing

**Description:** (P2) File - Print opens a print dialog with a preview using the same pan/zoom/rotate controls; Alt+double click centres the drawing on the page. A scale display (top left) with scale menu including Custom. Buttons: Print, Cancel, Printer Setup, Options, Preview. Options: Border Size (0 disables), Margins (top, bottom, left, right), Page Orientation, Print Colour (Colour, Monochrome gray scale, Black and white), Printer Units, Line Width Scale (default 1). Lines use the layer colour and pen width (a warning is shown that some printers print nothing for width 0); the view background is not printed. White prints as black in monochrome and black/white modes; in colour mode a colour equal to the background is inverted (also affects the display so layers matching the background stay visible).

**Acceptance:** a drawing with layer colour white prints visibly in Colour mode; print options are persisted in configuration.

## Open Questions

- Default grid scales above are proposals; the reference product lets users define them without stating defaults beyond the unit examples (1 mm / 10 mm, 1/16 in / 1 in).
