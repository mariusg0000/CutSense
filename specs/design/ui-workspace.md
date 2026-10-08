# UI workspace

WHAT: Defines the main window: shell (title bar, workspace tabs, command search), side panels (Browser, Libraries, Messages), the Inspector, the status bar, menus, the command interaction model, messages, and keyboard shortcuts.
HOW: A viewport-first window. Commands are grouped by task in three workspaces (Design, Machining, Output) and are reachable from their workspace bar, the command search, context menus, and shortcuts. Objects are edited in a contextual Inspector or by direct manipulation in the view. Visual style, themes, icons, and dialog conventions are in [ui-theme.md](ui-theme.md); viewing and selection mechanics in [ui-viewport.md](ui-viewport.md); document structure in [document-model.md](document-model.md).

## Scope

Window layout and generic UI behaviour. The contents of specific dialogs are specified with the feature that owns them (for example the resize dialog in [cad-editing.md](cad-editing.md)). UI text is original. The layout follows current CAD/CAM conventions (task workspaces, command search, contextual inspector, floating view controls) rather than the menu-and-toolbar layout of the reference product.

Approval (document scope): specification approved 2026-10-07; layout redesign approved 2026-10-08 (user: change menus, positions and logic freely, apply current ergonomics standards). Implementation of the redesign is planned in `plan.md` (UI redesign, U1 to U7).

Implemented: [ui-shell.md](../implemented/ui-shell.md) (limits listed there); earlier layout: [ui-config-app.md](../implemented/ui-config-app.md)

Rationale: the first layout (menu bar of ten long menus, one row of text buttons, fixed tree and grid on the left, fixed message list) clipped the toolbar at common window widths, buried frequent commands in long menus, and gave the view less room. Task workspaces show only the commands of the current stage of the flow (draw, machine, output), command search makes every command reachable by name, and floating view controls keep the view large.

## Requirements

### [X] Main window layout

**Superseded in part** by [ui-stages.md](ui-stages.md) (2026-10-08): the tab strip, Active Tool, activity rail, workspace bar, floating toolbox and Output panel are replaced; requirements below that conflict with it no longer apply.

**Description:** (P1) Regions:
1. **Title bar** (custom, drawn by the application, with native window buttons): application menu button, Undo, Redo, Save, the document name with a modified marker, the command search field, and the theme switch.
2. **Workspace bar:** optional, below the title bar, full width; the command groups of the active tab (see Workspaces). The tabs themselves are in the tab strip (item 4, see Tab strip and Active Tool).
3. **Activity rail:** a narrow vertical strip at the far left with icon buttons for the side panels **Browser**, **Libraries**, **Messages** (with an unread count badge). Clicking the active panel's icon collapses the side panel.
4. **Side panel:** left of the view, shows the selected rail panel; resizable, minimum width 260 px. Above the rail and the side panel, stretched over their full width, the tab strip (tabs **Design**, **Machining**, **Output** and the Active Tool button).
5. **Drawing view:** the 3D view (see [ui-viewport.md](ui-viewport.md)) with floating overlays: the toolbox of the active tab (left edge), the view controls (top right), and the command HUD (bottom centre, only while a command runs).
6. **Inspector:** in the left column below the side panel (vertical splitter between them), properties of the current selection; resizable and collapsible.
7. **Status bar:** see Status bar.
8. **Context menu:** right-click in the view, the Browser, or the Inspector; entries depend on the target.
Panel width, Inspector height, collapsed states, the active rail panel, the active workspace, and the window position, size and maximized state are restored at the next start. The window is usable down to 1024 x 700: workspace command groups that do not fit collapse into an overflow button; the left column (side panel and Inspector) collapses before the view shrinks below 480 px wide.

**Acceptance:** at 1280 x 820 and at 1024 x 700 all regions are visible and no command is clipped without an overflow button; panel widths survive a restart.

### [X] Workspaces

**Superseded in part** by [ui-stages.md](ui-stages.md) (2026-10-08): the tab strip, Active Tool, activity rail, workspace bar, floating toolbox and Output panel are replaced; requirements below that conflict with it no longer apply.

**Description:** (P1) Each workspace bar shows command groups as icon buttons with a short label below; groups have a caption. Tool commands (drawing tools) show a checked state while active. Groups (phase as in the command catalogue under Menus):
- **Design:** Create (Polyline, Line, Arc, Circle, Rectangle, Ellipse, Spline, Points, Text, Bitmap (P2), more drawing helpers in a drop-down), Modify (Join, Explode, Offset, Fillet, Trim, Break, Polyline submenu), Transform (Move, Rotate, Resize, Mirror, Align, Array, Polar array, Center), Combine (Union, Subtract, Intersect), Convert (To Region, To Polylines), Surface (From mesh, Extrude, Fill, Slice, Silhouette, Project, Heightmap, From bitmap), Inspect (Measure, Extremas).
- **Machining:** Operations 2D (Profile, Pocket, Drill, Engrave, V-Carve), Operations 3D (3D Profile (P2)), Turning and NC (Lathe, NC File, P3), Setup (New Part, Stock, Holding tabs), Toolpaths (Generate, primary button; a "toolpaths out of date" chip next to it when stale; Show toolpaths, Cut widths, Rapids, Filter).
- **Output:** Gcode (Produce, Edit, Post processor selection), Simulate (NC back-plot, P3), Export (DXF, STL), Print (P2).
Switching workspace does not change the selection, the view, or the running command. Ctrl+1, Ctrl+2, Ctrl+3 switch workspaces.

**Acceptance:** with entities selected, Machining - Profile inserts a Profile MOP into the active Part and selects it in the Browser and the Inspector; at 1024 px width the overflow button lists the hidden commands.

Rationale: the three workspaces follow the operating flow (draw or import, create MOPs, produce gcode), so each bar holds only the commands of the current stage.

### [X] Command search

**Description:** (P1) Ctrl+K (or clicking the search field in the title bar) opens a search popup over the view. Typing filters all commands by title, synonyms, and workspace (case-insensitive, substring and word-prefix match); each result shows icon, title, its workspace path, and its shortcut; disabled commands are shown dimmed and cannot run. Up/Down select, Enter runs, Esc closes. The five most recently run commands are listed first when the field is empty.

**Acceptance:** typing "pock" and Enter inserts a Pocket MOP for the selection; typing "undo" shows Ctrl+Z; a disabled command does not run.

Rationale: every command stays reachable by name without a long menu bar, and new users learn shortcuts from the results.

### [X] Browser panel

**Description:** (P1) The document tree of [document-model.md](document-model.md) (Drawing, Layers, entities, Machining, Parts, MOPs), with a type icon per node, the layer colour swatch, a visibility eye toggle on layers, Parts and MOPs, and dimmed text for hidden or disabled items. A filter field at the top narrows the tree by name. Selecting items shows them in the Inspector and selects entities in the view. MOPs can be reordered by drag and drop. Double-click renames (also F2).

**Acceptance:** typing a MOP name in the filter shows only matching nodes and their parents; clicking the eye on a layer hides its entities. Delivered ([document-session.md](../implemented/document-session.md#groups-and-entity-visibility)): an eye on every entity and group node, a top-level Groups node with member children, Hide/Show context commands, Space on any selected node including entities selected in the view, and Group/Ungroup commands (Ctrl+Shift+G, Ctrl+Alt+G) as specified in [document-model.md](document-model.md#-groups) (approved 2026-10-08).

### [X] Libraries panel

**Description:** (P1) System-wide data, replacing the former System tab: sections **Configuration** (same content as the options dialog), **CAM Styles**, **Tool Libraries**, **Post Processors**, **Materials** and **Machine Definitions** (reserved, empty sections in P1, no functionality). Selecting an item shows it in the Inspector. Each library supports the commands of [cam-styles-libraries.md](cam-styles-libraries.md) and [gcode-postprocessor.md](gcode-postprocessor.md) through its context menu.

**Acceptance:** selecting Configuration shows the options in the Inspector; the Materials and Machine Definitions sections exist but cannot be edited.

### [X] Inspector

**Description:** (P1) Shows the properties of the selection (Browser node, view selection, or Libraries item) with a header naming the object type, icon, and name.
- A search field filters rows by name; a Basic/Advanced toggle; sort by category or name.
- Categories are collapsible sections; their collapsed state is remembered per object type.
- Each row: name, editor matched to the value kind (number with unit suffix, text, check box, drop-down, colour, point with pick button, collection with an edit button), and for MOP rows the value state (Default, Auto, Value) as a small marker; rows holding an explicit Value show an accent marker and a reset button that returns them to the inherited value. The source style of an inherited value is shown as a muted hint.
- Help: the description of the focused row is shown in a collapsible help area at the bottom.
- Edits commit on Enter or focus loss; invalid input keeps the field marked with the error text below it until corrected or Esc reverts it.
- A multi-selection of the same type shows common rows; differing values are blank and editing sets all.

**Acceptance:** every property of every object shows a description in the help area; resetting a MOP Value row returns it to the style value; a collection editor opens from its row.

### [X] Status bar

**Description:** (P1) Segments separated by dividers: current mode or command name and its prompt; toggles for Snap to grid and Snap to object; drawing units (switches units on click, with confirmation); cursor coordinates X, Y (and Z in 3D views); zoom percentage; a background-work indicator while toolpaths or gcode are generated.

**Acceptance:** clicking the Snap to grid segment toggles snapping and its state; coordinates update while the mouse moves over the view.

### [X] Menus

**Description:** The command catalogue below lists every command with phase; each command is reachable from its workspace bar or a drop-down inside it, the command search, and where relevant the context menu. The application menu (title bar) holds File commands and application items. Phases:
- **File (application menu):** New, New from template, Open, Recent files, Save, Save As, Import (DXF, mesh files, Gerber (P2)), Print (P2), Options, Help, About, Check for new version, Exit.
- **View (view controls overlay and command search):** Zoom (Reset, Zoom To Fit, Zoom Actual Size), Show toolpaths / cut widths / stock / nests / rapids / direction arrows / grid / axis, Anti-alias, Wireframe, Snap to grid, Snap to object, XY/XZ/YZ plane, Perspective, Toolpath view filter, Apply Transformations, Rotation mode items.
- **Edit:** Undo, Redo, Cut, Copy, Paste, Paste format, Delete, Rename, Select All (all / on layer), Hide/Show selected, and the Design workspace commands: Convert (Region, Polyline), Join, Explode, Offset, Open Offset, Union, Subtract, Intersection, Trim, Fillet, Intersection Points, Break at Intersections, Transform (Move, Resize, Rotate, Align, Mirror, Array Copy, Polar Array Copy, Center), Polyline (Edit, Reverse, Clean, Break at points, Set start point, Arc Fit, Remove overlaps), Surface (Plane Slice X/Y/Z, Silhouette, Invert Faces, Edge Detect, Project Lines to Surface).
- **Draw:** Polyline, Circle, Points, Rectangle, Text, Arc, Spline, Line, Script object (P3), Bitmap (P2), More (Tangent, Flat Spiral, Spiral Path, Trochoidal Path, Ellipse), Surface (From Mesh File, From Bitmap, From Text File, Extrude, Extrude Solid, Fill), Points (Divide Geometry, Step Around Geometry, Fill Geometry, Offset Fill Geometry, Centers, Extents), Fill Region.
- **Machining:** Profile, Pocket, Drill, Engrave, V-Carve, 3D Profile (P2), Lathe (P3), NC File (P3), Generate Toolpaths, Produce GCode, Edit gcode, Holding Tabs (Autocalc, Add, Remove).
- **Script / Plugins / Toolkit (P3):** script run and editor entries, registered plugin entries, toolkit generators (see [cad-scripting.md](cad-scripting.md)); they appear as a fourth workspace **Automate** when present.
- **Tools:** see [utilities-tools.md](utilities-tools.md) and [config-system.md](config-system.md); in the Design workspace Inspect group and the command search.
The view context menu shows, by selection: Edit (Cut, Copy, Paste, Delete), the Transform, Modify and Polyline groups for entities, Holding Tabs for tab-capable MOPs, the machining operations for selected shapes, and View items (Zoom to fit, Select All, Select All On Layer).

**Acceptance:** every command in the catalogue is found by the command search; commands that do not apply to the selection are disabled everywhere they appear.

### [X] Command interaction model

**Description:** (P1)
- A running command shows the command HUD at the bottom centre of the view: command name, the prompt for the current step, a coordinate field (typed values x, y or @dx, dy are accepted directly by typing while the view has focus), and buttons Finish and Cancel. The HUD disappears when the command ends.
- Enter or the middle mouse button confirms a multi-point command; Esc cancels; clicking the first point of a polyline or pressing C closes it.
- A drawing tool stays active after finishing, so the next object can be drawn at once, until the **Select** tool is chosen (the first, fixed button of every toolbox), the middle button is clicked with nothing in progress, or Esc is pressed with nothing in progress. Esc with a step in progress cancels that step and keeps the tool. Edit commands (Move, Rotate, Trim, ...) and action commands run once. The text command repeats the text dialog until cancelled. There is no Repeat Commands option.
- Double-clicking an entity enters its edit mode (see [cad-entities.md](cad-entities.md)).
- Shift+drag moves selected objects freehand; Shift with arrow keys moves one minor grid unit, Shift+Ctrl with arrow keys one major grid unit.
- Commands reporting results (extremas, measure, toolpath statistics) write them to the Messages panel and show a short notification.

**Acceptance:** a polyline can be closed by C, by clicking its first point, or confirmed open with Enter; Esc during rotate leaves entities unchanged; the HUD is visible only while a command runs.

### [X] Messages and notifications

**Description:** (P1) The Messages panel lists timestamped messages with a severity icon (error, warning, info), a severity filter, Copy and Clear. Errors and warnings also appear as a notification at the lower right of the view that closes after 6 s (errors stay until dismissed); clicking it opens the Messages panel at that message. The rail badge counts unread errors and warnings. A Diagnostic Level setting (0 to 4) controls verbosity; at level 2 or higher, after toolpath or gcode generation, each MOP reports toolpath length (in drawing units), machining time, rapid time, and total. The estimate is approximate: rapids at a fixed speed of about 600 mm/min, vertical rapids ignored, and drill operations and plugin-based MOPs are excluded; for nested Parts the time is for one instance. Selecting a message that names a MOP selects that MOP.

**Acceptance:** at level 2 a generated Profile logs distance and duration lines; level 0 shows only errors; a generation error shows a notification and increments the badge.

Rationale: a fixed message strip took view height while mostly empty; notifications surface problems when they occur and the panel keeps the history.

### [~] Keyboard shortcuts

**Description:** (P1) Defaults. (P3) User remapping: `shortcuts.json` in the system folder maps command ids to gestures ("" removes one); the command *Save Shortcuts File* writes the current table as a starting point; changes apply at the next start; unusable or duplicate entries are reported and the default is kept. Shortcuts are shown in tooltips, menus, and command search results.

| Key | Action |
|-----|--------|
| Ctrl+K | Command search |
| Ctrl+1 / Ctrl+2 / Ctrl+3 | Design / Machining / Output workspace |
| Ctrl+A / Shift+Ctrl+A | Select all / all on active layer |
| Ctrl+B | Break at intersections |
| Ctrl+C, X, V | Copy, cut, paste |
| Shift+Ctrl+V | Paste format |
| Ctrl+E | Resize |
| Ctrl+F | Toolpath filter window |
| Ctrl+G | Toggle snap to grid |
| Ctrl+I | Convert to Region |
| Ctrl+J | Join |
| Ctrl+L | Align window |
| Ctrl+M | Move |
| Ctrl+N, O, S, Shift+Ctrl+S | New, open, save, save as |
| Ctrl+P | Convert to polylines |
| Ctrl+Q | Exit |
| Ctrl+R | Rotate |
| Ctrl+T | Regenerate all toolpaths |
| Ctrl+U | Union |
| Ctrl+W | Produce gcode |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Space | Hide/show selected layers, Parts, MOPs |
| Ctrl+Space | Lock/unlock selected layers |
| A, C, D, M, P, R, T | Draw arc, circle, point list (dots), measure, polyline, rectangle, text |
| Cursor keys | Pan the view |
| Shift+cursor / Shift+Ctrl+cursor | Move selection by minor / major grid unit |
| Page Up or numpad -, Page Down or numpad + | Zoom out, zoom in |
| Home | Reset view |
| Del | Delete selected objects, layers, MOPs |
| F1 | Help |
| F2 | Rename selected item |
| F5 | Run selected script entity (P3) |
| Ctrl+Tab | Toggle focus between drawing view and Browser |
| Esc | Cancel current command, then close popups, then clear the selection |

**Acceptance:** each shortcut performs its action when the drawing view has focus; there are no duplicate bindings.

### [~] Localisation

**Description:** (P3) UI language selectable in configuration; translation files are separate from the program and can be updated from a download command in the Tools menu; a restart applies the change. English is always available.

**Acceptance:** with a missing translation key the English text is shown.

### [X] Configurable toolbox

**Superseded in part** by [ui-stages.md](ui-stages.md) (2026-10-08): the tab strip, Active Tool, activity rail, workspace bar, floating toolbox and Output panel are replaced; requirements below that conflict with it no longer apply.

**Description:** The drawing palette (left edge of the view, layout item 5) is a user-configurable toolbox, one per workspace tab (see Workspace modes). Delivered: one toolbox per tab with its own default (Design: Polyline, Rectangle, Circle, Arc, Line, Text, Move, Rotate, Offset, Join; Machining: Profile, Pocket, Drill, Engrave, V-Carve, Auto tabs, Generate; Output: Produce, Edit Gcode, Export DXF); the "+" picker of a tab lists only that tab's commands plus the neutral commands (file, edit, view, tools, help, which belong to no workspace); All tools leaves the toolbox and is replaced by the Active Tool menu (see Tab strip and Active Tool). It lists command buttons (icon from the command definition). The fixed first button **Select** is not part of the saved list. The user can add a command (a picker with search), remove a button, move it up or down, and reset the tab's list to its default, through an always-visible "+" button and a right-click menu on any toolbox button. The toolboxes are persistent (saved with the other layout options). Commands that no longer exist (for example a removed plugin) are skipped. When the view is too short, the toolbox wraps into a second column. The workspace bar (item 2) is optional: hidden by default, toggled by a persistent command "Workspace bar"; the workspace tabs are in the tab strip.

**Acceptance:** the default set of each tab is shown on first start; add, remove, move and reset survive a restart; every command is reachable from the Active Tool menu; the toolbox stays inside the view; hiding the workspace bar frees its height.

**Implemented:** [ui-shell.md](../implemented/ui-shell.md)

**Approval:** approved 2026-10-08 (user "go"; assumptions: one toolbox for all workspaces, edit = add/remove/reorder only, reorder by menu not drag and drop, no custom icon or label).

Rationale: the bars use much vertical space and many commands are rarely used; keeping only the needed commands within reach, with the rest one dropdown away, frees space without removing functionality. One toolbox per tab: the tab matches the task (drawing, machining, output), so the tools shown fit it.

Approval (per-tab toolboxes): approved 2026-10-08 (user "go", plan `plan.md` Workspace modes).

### [X] Workspace modes

**Superseded in part** by [ui-stages.md](ui-stages.md) (2026-10-08): the tab strip, Active Tool, activity rail, workspace bar, floating toolbox and Output panel are replaced; requirements below that conflict with it no longer apply.

**Description:** The tabs are modes of work, not only command sets. Design = CAD, Machining = CAM, Output = gcode and export.
- **Toolboxes:** one per tab (see Configurable toolbox), each starting with the fixed **Select** button (not removable, not in the picker); CAD commands never appear in the Machining toolbox or picker and the reverse.
- **CAD lock in Machining:** selection, zoom and pan work; every CAD modification is blocked (Design commands, drawing tools, Inspector edits of entities, double-click entity edit, dragging points, cut, paste, delete of entities). MOP, Part and holding-tab edits are allowed; Delete still removes MOPs and Parts. CAD buttons are shown disabled; a blocked command gives the status-bar message "Not available in Machining (CAD is locked)".
- **Undo in Machining:** Undo is allowed only when the last undo step was recorded in Machining, so Machining never reverts a CAD change; Redo follows the same rule. In Design and Output undo is unrestricted.
- **Regeneration:** no automatic regeneration while in Design; toolpaths drawn there are the last generated ones (they may be stale, no extra marker). Entering Machining or Output regenerates when the document changed since the last generation and MOPs exist. Inside Machining the debounced auto-regeneration (option Auto regenerate toolpaths) stays.
- **Output view:** the drawing view stays (it shows the toolpaths); a gcode panel is docked under it, visible only in Output: a status line ("Up to date" or "Out of date, produce again"), the Produce button, and the last produced gcode as read-only monospace text. Output keeps the last gcode and the document revision it was produced from; after any later change the status is out of date and Produce stays available. Editing stays in the Edit Gcode dialog.
- Not covered here: the handling of a MOP whose referenced entity was deleted in Design (decided later); the gcode simulator (later, as a separate tab).

**Acceptance:** each tab shows its own default toolbox; the picker of a tab never lists another tab's commands; in Machining no CAD change is possible by any path while selection works; Undo in Machining never reverts a CAD change; after a Design edit, entering Machining shows regenerated toolpaths; Output shows "Out of date" after any change following the last Produce.

**Implemented:** [ui-shell.md](../implemented/ui-shell.md)

**Approval:** approved 2026-10-08 (user "go", plan `plan.md` Workspace modes).

Rationale: locking CAD in Machining protects the geometry that MOPs and toolpaths reference; the undo rule keeps that lock intact; regenerating on entry keeps Design edits fast and Machining always current; the out-of-date notice prevents sending old gcode to the machine.

### [X] Tab strip and Active Tool

**Superseded in part** by [ui-stages.md](ui-stages.md) (2026-10-08): the tab strip, Active Tool, activity rail, workspace bar, floating toolbox and Output panel are replaced; requirements below that conflict with it no longer apply.

**Description:** The tabs **Design**, **Machining**, **Output** leave the title area (the header has one row) and form a strip above the left area (rail and side panel), stretched over its full width; each tab is a rectangular button with the icon above the text.
- **Active Tool:** a button right of the tabs and of the Sim button, same shape and size; the label "Active Tool" on top, the icon and title of the active command below. It shows the last tool (including Select) started from any source (toolbox, menu, command search, shortcut), remembered per tab, and is highlighted while that tool runs; one-shot commands such as Import or Generate do not replace it. A click opens a menu with the current tab's commands plus the neutral ones; choosing one runs it once without adding it to the toolbox.
- When the side panel is hidden (rail toggle or narrow window), the tabs and Active Tool move into the rail as icon-only buttons stacked at the top. Side panel text that does not fit ends with an ellipsis.
- The optional workspace bar stays below the header, full width, following the active tab.
- A **Sim** button (disabled, "not available yet") sits between the tabs and Active Tool; it becomes the Sim tab when the simulator is delivered.

**Acceptance:** the header has one row; Active Tool shows the last command per tab and its menu runs any valid command of the tab without changing the toolbox; with the side panel hidden the tabs stay reachable in the rail.

**Implemented:** [ui-shell.md](../implemented/ui-shell.md)

**Approval:** approved 2026-10-08 (user "go", plan `plan.md` Workspace modes).

Rationale: the tab strip frees a full-width header row; Active Tool lets a rarely used command run once without changing the toolbox.

### [ ] Help and update check

**Description:** (P1) Help opens the manual (F1). A check for new version downloads a tiny text file with the latest version number only; it can be run on demand and optionally at start (setting). No other data is transmitted.

**Acceptance:** with Check Version At Start off, no network access occurs at launch.

## Open Questions

- Whether the manual is bundled offline or opened online is decided at packaging time.
