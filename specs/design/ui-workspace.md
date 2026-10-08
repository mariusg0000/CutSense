# UI workspace

WHAT: Defines the main window layout, the tree views, the property grid, menus, toolbar, message window, command interaction model, and keyboard shortcuts.
HOW: A single main window with a 3D drawing view on the right and, on the left, a tree above a property grid. All objects are edited through the property grid or by direct manipulation in the view. Viewing and selection mechanics are in [ui-viewport.md](ui-viewport.md); document structure in [document-model.md](document-model.md).

## Scope

Window layout and generic UI behaviour. The contents of specific dialogs are specified with the feature that owns them (for example the resize dialog in [cad-editing.md](cad-editing.md)). UI text is original; the layout below follows common CAM conventions.

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [ui-config-app.md](../implemented/ui-config-app.md)

## Requirements

### [ ] Main window layout

**Description:** (P1) Eight regions:
1. **Drawing view:** the 3D view of geometry and toolpaths (see [ui-viewport.md](ui-viewport.md)).
2. **Tree view:** upper left, with two tabs, **Drawing** and **System**.
3. **Property grid:** lower left, shows properties of the selected tree item or view selection. A draggable splitter separates tree and grid.
4. **Menu bar:** File, View, Edit, Draw, Machining, Script, Plugins, Tools, Toolkit, Help.
5. **Toolbar:** below the menu bar.
6. **Message window:** below the drawing view; errors, warnings, information, and calculation results.
7. **Context menu:** right-click in the drawing view; entries depend on the selection.
8. **System tab:** access to global settings and libraries (see below).
The view also shows a status bar with the current mode (for example "Drag"), a one-line prompt describing the next step of an active command (shown at the top of the drawing view), and the cursor coordinates (lower right).

**Acceptance:** all regions are visible on start; the prompt line updates at each step of a multi-click command.

### [ ] Drawing tab

**Description:** (P1) Shows the tree defined in [document-model.md](document-model.md). Selecting items shows their properties below. The property grid toolbar offers: sort by category or alphabetically; Basic/Advanced toggle; a help toggle that shows a short description of the selected property in a panel under the grid. The grid supports editing collections (points, nest items, etc.) in a dialog opened from a "(Collection)" row with an ellipsis button, and "pick in drawing" buttons (ellipsis or crosshair) next to point and ID properties.

**Acceptance:** every property of every object shows a description in the help panel; collection editors open from the ellipsis.

### [ ] System tab

**Description:** (P1) A second tree for system-wide data, with folders: **Configuration** (same content as Tools - Options), **CAM Styles** (libraries of styles), **Tool Libraries**, **Post Processors**, **Materials** and **Machine Definitions** (reserved, empty folders in P1; no functionality). Each library supports the commands in [cam-styles-libraries.md](cam-styles-libraries.md) and [gcode-postprocessor.md](gcode-postprocessor.md).

**Acceptance:** selecting Configuration shows the options grid; the Materials and Machine Definitions folders exist but cannot be edited.

### [ ] Menus

**Description:** Menu content, with phase:
- **File:** New, New from template, Open, Save, Save As, Print (P2), Export (DXF, STL), recent files, Exit.
- **View:** Zoom (Reset, Zoom To Fit, Zoom Actual Size), Show toolpaths / cut widths / stock / nests / rapids / direction arrows / grid / axis, Anti-alias, Wireframe, Snap to grid, Snap to object, Window opacity, XY/XZ/YZ plane, Toolpath view filter, Apply Transformations, Rotation mode items.
- **Edit:** Undo, Redo, Cut, Copy, Paste, Paste format, Delete, Select All (all / on layer), Convert (Region, Polyline), Join, Explode, Offset, Open Offset, Union, Subtract, Intersection, Trim, Fillet, Intersection Points, Break at Intersections, Transform (Move, Resize, Rotate, Align, Mirror, Array Copy, Polar Array Copy, Center), Polyline (Edit, Reverse, Clean, Break at points, Set start point, Arc Fit, Remove overlaps), Surface (Plane Slice X/Y/Z, Silhouette, Invert Faces, Edge Detect, Project Lines to Surface), Move.
- **Draw:** Polyline, Circle, Points, Rectangle, Text, Arc, Spline, Line, Script object (P3), Bitmap (P2), More (Tangent, Flat Spiral, Spiral Path, Trochoidal Path, Ellipse), Surface (From Mesh File, From Bitmap, From Text File, Extrude, Extrude Solid, Fill), Points (Divide Geometry, Step Around Geometry, Fill Geometry, Offset Fill Geometry, Centers, Extents), Fill Region.
- **Machining:** Profile, Pocket, Drill, Engrave, V-Carve, 3D Profile (P2), Lathe (P3), NC File (P3), Generate Toolpaths, Produce GCode, Edit gcode, and the Holding Tabs submenu (Autocalc, Add, Remove).
- **Script / Plugins / Toolkit:** script run and editor entries (P3); registered plugin entries (P3); toolkit generators such as timing pulleys (P3, see [cad-scripting.md](cad-scripting.md)).
- **Tools:** see [utilities-tools.md](utilities-tools.md) and [config-system.md](config-system.md).
- **Help:** manual, about, check for new version.
The right-click context menu repeats View, Transform, Edit, Draw, Machining, Select All, Select All On Layer, Cut/Copy/Paste, Undo/Redo, Polyline and Holding Tabs submenus (the last two only when relevant items are selected).

**Acceptance:** every command in the lists above is reachable from the menu bar; commands that do not apply to the selection are disabled.

### [ ] Toolbar

**Description:** (P1) Buttons in groups: file (New, Open, Save); a **Units** drop-down; undo and redo; view toggles (axis, grid); drawing tools (polyline, circle, point list, rectangle, text, arc, surface-related tools in P2, script in P3, bitmap in P2); MOP buttons (Profile, Pocket, Engrave, Drill, V-Carve, 3D Profile (P2), NC File (P3)). Lathe has no toolbar button (menu only, P3). Tool buttons are active tools: the active tool stays selected and repeats until Esc or the middle mouse button (setting Repeat Commands).

**Acceptance:** clicking a MOP button with matching entities selected inserts the MOP into the active Part and selects it.

### [ ] Command interaction model

**Description:** (P1)
- A command shows a prompt for each input; inputs are mouse clicks (with snap), typed values in the prompt, or keyboard coordinates.
- Enter or the middle mouse button confirms a multi-point command; Esc cancels; clicking the first point of a polyline or pressing C closes it.
- Draw tools are repeated after finishing when Repeat Commands is on; the text command repeats the text dialog until cancelled.
- Double-clicking an entity enters its edit mode (see [cad-entities.md](cad-entities.md)).
- Shift+drag moves selected objects freehand; Shift with arrow keys moves one minor grid unit, Shift+Ctrl with arrow keys one major grid unit.
- Commands reporting results (extremas, measure, toolpath statistics) write them to the message window.

**Acceptance:** a polyline can be closed by C, by clicking its first point, or confirmed open with Enter; Esc during rotate leaves entities unchanged.

### [ ] Message window

**Description:** (P1) Shows timestamped messages with severity (error, warning, info). A Diagnostic Level setting (0 to 4) controls verbosity; at level 2 or higher, after toolpath or gcode generation, each MOP reports toolpath length (in drawing units), machining time, rapid time, and total. The estimate is approximate: rapids at a fixed speed of about 600 mm/min, vertical rapids ignored, and drill operations and plugin-based MOPs are excluded; for nested Parts the time is for one instance. Tools - Clear messages empties it. Selecting an error that names a MOP selects that MOP.

**Acceptance:** at level 2 a generated Profile logs distance and duration lines; level 0 shows only errors.

### [ ] Keyboard shortcuts

**Description:** (P1) Defaults (all user-remappable in P3):

| Key | Action |
|-----|--------|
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
| Ctrl+O, S | Open, save |
| Ctrl+P | Convert to polylines |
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
| Ctrl+Tab | Toggle focus between drawing view and tree for the selected entity |
| Esc | Cancel current command |

**Acceptance:** each shortcut performs its action when the drawing view has focus; there are no duplicate bindings.

### [ ] Localisation

**Description:** (P3) UI language selectable in configuration; translation files are separate from the program and can be updated from a download command in the Tools menu; a restart applies the change. English is always available.

**Acceptance:** with a missing translation key the English text is shown.

### [ ] Help and update check

**Description:** (P1) Help opens the manual (F1). A check for new version downloads a tiny text file with the latest version number only; it can be run on demand and optionally at start (setting). No other data is transmitted.

**Acceptance:** with Check Version At Start off, no network access occurs at launch.

## Open Questions

- Whether the manual is bundled offline or opened online is decided at packaging time.
