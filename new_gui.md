# New GUI: Design Proposal and Implementation Guide

Status: proposal, not approved for implementation.
Date: 2026-10-08.
Sources: two independent UI analyses (shell code, specs, Xvfb screenshots of the Design, Machining and Output tabs), merged; user decision: the toolbox stays customizable.

This document is self-contained: it lists every decision, the target behavior of every UI element, the code changes per file, the persistent-state transition, the implementation tasks in order, and the verification. After approval its design part moves to `specs/design/ui-workspace.md` and the task list to `plan.md`.

---

## 1. Goals

1. Simple, ergonomic, modern, intuitive interface; fewer places to look for a command.
2. Main navigation in one fixed place that never moves or changes form.
3. One command surface per stage (the stage bar), completed by the context menu and Ctrl+K search; no parallel mechanisms competing for the same job.
4. The active tool is never ambiguous.
5. What is previewed, simulated and exported is the same result.
6. Controls do what they say (visibility is not machining inclusion; display toggles do not invalidate gcode).
7. Remove rarely used surface; add later when needed.

Non-goals: new CAM algorithms, a free docking system, a new data model for machining setup, localisation work, in-app shortcut editor.

## 2. Problems found (current state)

| # | Problem | Evidence |
|---|---|---|
| P1 | Main tabs live above the left column; when the side panel closes they move into the rail as icons. Navigation changes place and form. | `MainWindow.Tabs.cs`, `MainWindow.Panels.cs` `UpdatePanelLayout` (`_tabStrip` / `_railTabHost`) |
| P2 | Eight command places: header, tab strip, Active Tool menu, rail, floating toolbox, view overlay (10 icons), workspace bar (hidden by default), context menu, plus Ctrl+K. | `MainWindow.Shell.cs`, `Overlays.cs`, `Toolbox.cs`, `Commands.cs` |
| P3 | Active Tool mixes two jobs: shows the last tool (also after it ended, "None" otherwise) and opens the command catalogue. | `MainWindow.Tabs.cs` `ActiveToolButton`, `FillAllTools` |
| P4 | Sim looks like a tab but is a mode toggle; it produces its own gcode in memory, separate from the gcode shown in Output. Simulated and exported text can differ. | `MainWindow.Simulator.cs` `EnterSimulator` (`_ws.ProduceGcode()`), `MainWindow.Output.cs` |
| P5 | The eye icon next to a Part or MOP toggles `Enabled` (excluded from machining), while its tooltip says "Hide". | `DrawingTree.cs:155-159`, `Workspace.ToggleEnabled` |
| P6 | Show Toolpaths / Stock / Rapids / Cut Widths call `Workspace.Touch()` -> `Revision++`: produced gcode turns "Out of date", toolpaths regenerate, the drawing is marked changed by a display toggle. `GenerateToolpaths` also bumps `Revision`. | `MainWindow.Commands.cs` `Toggle`, `Workspace.cs:300`, `Workspace.cs:647` |
| P7 | A MOP's geometry link is edited as text (`Primitive IDs`, `Group IDs`) in the collapsed More section. | `PropertyRows.cs:378-380` |
| P8 | Toolbox mixes tools that need no selection (draw) with commands disabled without a selection (transform) and duplicates the Output panel's Produce button. | screenshots, `ToolboxLayout.Defaults` |
| P9 | Tree and Inspector share the left column height; a long MOP Inspector competes with the tree. Empty Inspector shows Filter / A-Z / Advanced / Help with no content. | screenshots, `PropertyGrid.cs` |
| P10 | View overlay: 10 unlabeled icons (fit, XY, XZ, YZ, perspective, free view, grid, axis, toolpaths, stock). | `MainWindow.Overlays.cs` `ViewTools` |
| P11 | Status bar "Grid" means snap to grid, not show grid. | `MainWindow.Panels.cs` `_snapGrid` |
| P12 | Stock, origin, post processor (the machining setup) have no visible entry point; they hide in the Machining node properties. | `PropertyRows.cs:242-269` |
| P13 | Plugins are attached to the Output workspace; the theme switch sits in the header. | `MainWindow.Shell.cs` |

## 3. Decisions

| Id | Decision | Rationale |
|---|---|---|
| D1 | Three stages: **Design**, **Machining**, **Preview & Export** (id `ws.output` kept). Shown as a segmented control centred in the header. Ctrl+1..3 unchanged. | Fixed navigation (P1); keeping the id avoids an options transition. |
| D2 | One **stage bar** under the header: fixed Select, the stage's group menus, the **customizable toolbox** (pinned tools per stage, same model as today), the stage's primary actions on the right. | One command surface (P2, P8); user decision: toolbox stays customizable. |
| D3 | The floating toolbox overlay, the workspace bar (ribbon + `OverflowBar` groups), the Active Tool button, the tab strip and the activity rail are removed. | P1, P2, P3. |
| D4 | Toolbox customization keeps today's behavior and data (`Options.Toolboxes`, `ToolboxLayout`): "+" picker (current stage commands + neutral ones), right click Remove / Move left / Move right / Reset toolbar, saved on exit. Only its place changes (horizontal, inside the stage bar). | User decision; reuse. |
| D5 | Layout: **Project** panel left, **Properties** panel right, **Messages/Agent** bottom panel; each collapsible and resizable, sizes persisted. No free docking. | P9; stable positions. |
| D6 | The active tool is shown only in the HUD (icon, tool name, prompt, tool actions) and by the checked button in the stage bar. | P3. |
| D7 | **Preview & Export** merges Output and Sim: one in-memory result (`GcodePreview`) feeds three views: Toolpaths, Simulation, G-code. Export writes exactly that text. Export is disabled while the preview is out of date. | P4. |
| D8 | Document revision split: `Revision` (any change, used by view caches) and new `ContentRevision` (changes that affect toolpaths or gcode). Display toggles and toolpath generation do not bump `ContentRevision`. Regeneration and gcode staleness use `ContentRevision`. | P6. |
| D9 | Visibility and machining inclusion are separate controls: eye = visibility (layers, groups, entities); checkbox = Include in machining (Parts, MOPs). `Workspace.ToggleEnabled` is split. | P5. |
| D10 | MOP Inspector gets a **Geometry** section (count, highlight in the view, Edit pick mode). Primitive/Group IDs rows stay in More for power use. | P7. |
| D11 | **Setup** button in Machining selects the Machining node (stock, origin, post) in Properties. With nothing selected, Properties shows the Drawing (Design) or Machining (Machining, Preview & Export). | P12; no parallel data model. |
| D12 | CAD lock extends to Preview & Export (same rules as Machining). Undo/Redo in a locked stage apply only to steps recorded in that stage (existing `UndoStack` scope, generalised from `ws.machining` to the current stage id). This is a deliberate contract change. | Review stage must not alter geometry silently. |
| D13 | View controls condensed to 4: Fit, View (dropdown), Free View, Display (dropdown). | P10. |
| D14 | Status bar labels: Grid snap, Object snap; Show Grid lives in Display. Messages badge and Agent indicator in the status bar open the bottom panel. | P11. |
| D15 | Libraries move to a non-modal **Libraries** window (tree + property grid), opened from the menu, the header settings menu and the MOP Tool row ("Manage..."). | Rail removal; libraries are occasional. |
| D16 | Theme moves to Options (already an Options row). Plugins move to the application menu, scoped to Design for the CAD lock. | P13. |
| D17 | Deferred (not in this change): export scope selector in Preview (Part/MOP export stays in the tree context menu), empty-document guidance, click-on-message selects object, multi-DPI test matrix, "Pin to toolbar" from menus. | KISS. |

Open point for the user (default applied if not answered): **D2 places the customizable toolbox horizontally in the stage bar**. Alternative: keep it as the vertical floating overlay at the left edge of the view (then the stage bar holds only menus and primary actions). Default: stage bar.

## 4. Target layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ ☰  ↶ ↷ 💾  part*        [ Design | Machining | Preview & Export ]   ◧ ◨  🔍 ⚙ │  header 40 px
├──────────────────────────────────────────────────────────────────────────────┤
│ ▶Select │ Draw▾ Modify▾ Transform▾ Combine▾ Surface▾ Inspect▾ │ ⌇ ▭ ○ ◠ / T ✥ ⟳ » + │ Import▾ │  stage bar 40 px
├──────────────┬────────────────────────────────────────────────┬──────────────┤
│ Project      │                         ⤢  View▾  ✥  Display▾  │ Properties   │
│ [filter]     │                                                │              │
│ ▾ part       │                                                │ (selection,  │
│   ▾ Default  │                 Viewport                       │  MOP, or     │
│   ▸ Machining│                                                │  Drawing /   │
│              │                                                │  Machining)  │
│              │   [⌇ Polyline · next point │ x, y │ Close │ Finish │ Cancel ] │
├──────────────┴────────────────────────────────────────────────┴──────────────┤
│ Messages | Agent                              (collapsible, closed by default) │
├──────────────────────────────────────────────────────────────────────────────┤
│ Ready │ notice │ ⟳           Grid snap │ Object snap │ mm │ X Y │ 278% │ ⚠ 2 │ ● │  status bar 28 px
└──────────────────────────────────────────────────────────────────────────────┘
```

Sizes: Project default 260 px (min 200); Properties default 340 px (min 280); bottom panel default 180 px (min 100); viewport min 480 px. When the window is too narrow, Project collapses first, then Properties (layout only; stored state unchanged), same rule as today's `MinView`.

## 5. Element inventory (current -> new)

| Current element | Fate | New place |
|---|---|---|
| Header: app menu, undo, redo, save, document name, search | kept | header (document name gets `*` when dirty) |
| Header: theme combo | moved | Options (Theme row); header ⚙ menu |
| Tab strip Design/Machining/Output | moved | header segmented control |
| Sim tab | merged | Preview & Export > Simulation view |
| Active Tool button + menu | removed | HUD + checked button; catalogue = stage menus + Ctrl+K |
| Rail: Browser | moved | Project panel (left) |
| Rail: Libraries | moved | Libraries window |
| Rail: Messages | moved | bottom panel (Messages tab) + status badge |
| Rail: Agent | moved | bottom panel (Agent tab, shown when the server is enabled) + status indicator |
| Rail: Inspector toggle | moved | header ◨ toggle |
| Workspace bar (ribbon) + overflow | removed | stage menus |
| Floating toolbox (Select + list + "+") | moved | stage bar (Select + pinned list + "+"), customization unchanged |
| Toolbox "All tools" content | removed | stage menus |
| View overlay (10 icons) | condensed | Fit, View▾, Free View, Display▾ |
| Command HUD | kept, extended | tool icon + name, tool actions |
| Output panel (Produce, status, text) | merged | Preview & Export bar + G-code view |
| Inspector (left, under tree) | moved | Properties panel (right) |
| Inspector Filter / A-Z / Help toggle | removed in Properties | kept only in the Libraries window and Options; descriptions as label tooltips |
| Status: Grid / Snap | renamed | Grid snap / Object snap |
| Toasts | kept | click opens the bottom panel at the message |
| Ctrl+K search | kept | unchanged |
| Context menus (view, tree) | kept, scoped | view menu depends on the stage |

## 6. Element specifications

### 6.1 Header (`MainWindow.Shell.cs` `BuildShellTop`)

Columns: `☰` | undo, redo, save | document name | (star) | segmented stages (centred) | (star) | ◧ Project toggle, ◨ Properties toggle | search field (Ctrl+K hint) | ⚙.

- Stage control: three `ToggleButton`s in one bordered group, icon + label, checked = current stage. Tooltip "Design (Ctrl+1)". Click -> `SetWorkspace(i)`.
- ◧ / ◨: toggle `Options.ProjectPanelOpen` / `Options.PropertiesPanelOpen` (commands `panel.project`, `panel.properties`).
- ⚙ menu: Options..., Libraries..., Theme ▸ (Dark, Warm, Cool; checked current), Save Shortcuts File.
- Document name: `name` + `*` when `_ws.Dirty`.

### 6.2 Stage bar (new file `MainWindow.StageBar.cs`, replaces `Tabs.cs`, `Toolbox.cs` UI part and the workspace bar in `Shell.cs`)

Layout left to right: `[Select]` (Design and Machining only) | stage menus | pinned toolbox (`OverflowBar`, "»" for hidden buttons) + "+" | spacer | primary actions (right).

Menu buttons: icon + label + chevron; a `MenuFlyout` built from the stage definition (reuse `Sub`, `ToMenuItem`, `RefreshMenu`). A menu button is shown checked while a tool from its items runs.

Pinned buttons: icon only (tooltip with title and shortcut), `ToggleButton` for tools (checked while running), `Focusable = false`. Right click: Remove, Move left, Move right, separator, Reset toolbar (`ToolboxLayout.Remove/Move/Reset`). "+" opens the existing picker flyout (search via `CommandSearch`, current stage commands + neutral ones, excluding `tool.select`).

Stage definitions (replace the `Workspaces` groups in `Shell.cs`; `PathOf` and `WorkspaceOf` keep working on them; every command that modifies CAD must stay inside a Design menu so the lock covers it):

**Design**
- Draw▾: Polyline, Rectangle, Circle, Arc, Ellipse, Spline, Line, Points, Text, Bitmap...; ─; Point patterns ▸ (Divide, Step, Fill, Offset Fill, Centers Of Geometry, Extents Of Geometry); Script ▸ (Script Object, Run Selected Script, Run Script File...).
- Modify▾: Join, Explode, Offset, Fillet, Trim, Break; ─; Shape ▸ (Open Offset, Trim Inside, Trim Outside, Intersection Points); Polyline ▸ (Reverse, Clean, Break At Points, Set Start, Arc Fit, Remove Overlaps); Convert ▸ (To Region, To Polylines).
- Transform▾: Move, Rotate, Resize, Mirror, Align, Array, Polar Array; ─; Center Extents, Center Points, Matrix, Apply Transform.
- Combine▾: Union, Subtract, Intersect; ─; Group, Ungroup.
- Surface▾: Extrude, Extrude Solid, Fill, Silhouette, Project Lines to Surface; Slice ▸ (X, Y, Z); Invert Faces, Edge Detect; ─; From Mesh File..., From Bitmap..., Heightmap Generator....
- Inspect▾: Measure, Extremas.
- Right: Import▾ (Import DXF..., Import Gerber..., From Mesh File..., From Bitmap...).
- Pinned defaults (unchanged): Polyline, Rectangle, Circle, Arc, Line, Text, Move, Rotate, Offset, Join.

**Machining**
- Setup (button, `mach.setup`).
- Operation▾: Profile, Pocket, Drill, Engrave, V-Carve, 3D Profile, Lathe (experimental), NC File...; ─; Generate Toolpaths (Ctrl+T).
- Holding Tabs▾: Autocalc, Add Tab, Remove Tab, Clear Tabs; the menu button is enabled only when a single MOP is selected (the commands keep their own enabled tests).
- Pinned defaults: Profile, Pocket, Drill, Engrave, V-Carve, Generate Toolpaths.
- Right: "Preview & Export →" (switches stage; command `ws.output`).

**Preview & Export**
- View switch (segmented): Toolpaths | Simulation | G-code (commands `preview.toolpaths`, `preview.simulation`, `preview.gcode`).
- Post processor: ComboBox bound to `Machining.PostProcessor` (blank = default), edited through `_ws.Set` (undoable, recorded in this stage).
- Status chip: "Up to date" / "Out of date" / "No operations"; warnings count from the last preview ("2 warnings", click opens Messages).
- Update (`preview.update`): enabled when out of date.
- Pinned toolbox (default empty) + "+".
- Right: **Export G-code...** (primary style, `mach.produce`, Ctrl+W), Open in Editor (`mach.editGcode`, enabled after an export).

Plugins: `☰ > Plugins ▸`; `WorkspaceOf("plugin.*")` returns `ws.design` (blocked in locked stages).

### 6.3 Project panel (left; `MainWindow.Panels.cs`, `DrawingTree.cs`)

- Header row: "Project" + filter box (existing `_treeFilter`) + collapse button.
- Content: the existing `DrawingTree` (layers, groups, entities, Machining, Parts, MOPs).
- Stage accent: on `SetWorkspace`, Design expands the layers and collapses the Machining node; Machining and Preview & Export collapse the layers and expand Machining (new `DrawingTree.FocusSection(bool machining)` using `_collapsed`). The user can still expand anything.
- Row controls: Layers, groups, entities: eye button = `Workspace.ToggleVisible` (tooltip Hide/Show). Parts and MOPs: `CheckBox` = `Workspace.ToggleEnabled` (tooltip "Include in machining"); disabled ones keep the 0.45 opacity.
- Context menus: unchanged except MOP/Part "Disable/Enable" -> "Exclude from machining / Include in machining"; Layer/Entity "Hide/Show" call `ToggleVisible`.

### 6.4 Properties panel (right)

- Hosts `_grid` (`PropertyGrid`) or `_mopInspector` (`MopInspector`), as today.
- `PropertyGrid` gets a `compact` mode used here: no filter box, no A-Z, no Help toggle and no help area; Advanced toggle kept; row descriptions become label tooltips. The Libraries window and Options keep the full mode.
- Empty selection: shows the Drawing (Design) or the Machining node (Machining, Preview & Export) with a muted line "Nothing selected - showing Drawing/Machining".
- Locked stages: entity and layer rows read-only (existing `Locked`).

**MOP Inspector: Geometry section** (`MopInspector.cs`, after the header section, before Tool):
- Line: "3 objects" or "3 objects, 1 group"; missing ones in the Warning token: "2 missing".
- While a single MOP is selected, its source entities are drawn highlighted in the view (new `ViewportControl.Highlight` set, Accent token, not the selection).
- **Edit** button starts the pick mode `PickSourcesTool`:
  - allowed under the CAD lock (does not modify entities);
  - starts with the MOP's sources as the working set (drawn highlighted);
  - click on an entity toggles it in the set; window selection adds;
  - Properties stays on the MOP while the tool runs (the tree selection sync is ignored for the inspector);
  - HUD: "MOP geometry · click shapes to add or remove", Finish (Enter), Cancel (Esc);
  - Finish -> `Workspace.SetMopSources(mop, entities)`: one undo step; sets `PrimitiveIds` to the entity ids and clears `GroupIds` only if the user removed or added a group member (otherwise groups are kept); bumps `ContentRevision`.
- Tool row: add "Manage..." link that opens the Libraries window at the tool library.

### 6.5 Viewport overlays (`MainWindow.Overlays.cs`)

- Top right: Fit (`view.fit`); View▾ (XY, XZ, YZ, ─, Perspective (check), Reset (Home)); Free View (`view.freeView`, toggle); Display▾ (Show Grid, Show Axis, ─, Show Toolpaths, Show Rapids, Show Cut Widths, Show Stock, ─, Toolpath View Filter...).
- HUD (bottom centre, only while a tool runs): tool icon, tool name (semibold) and prompt, coordinate field, tool action buttons (Polyline: Close), Finish, Cancel. The prompt text of the tools already starts with the name ("Polyline: ..."); the HUD splits on the first ": " to style the name.
- Toasts: unchanged; click opens the bottom panel at the message.

### 6.6 Bottom panel (new layout row; `MainWindow.Messages.cs`, `MainWindow.AgentPanel.cs`)

- Tabs: Messages | Agent (Agent tab visible only when `Options.AgentServerEnabled`).
- Messages: existing severity filters, Copy, Clear, list.
- Agent: existing state, current call, Stop, history.
- Opened by: status badge, status agent indicator, toast click, command `panel.messages`; closed by the same toggle or its close button. `Options.MessagesOpen`, `Options.MessagesHeight` persisted.
- Unread count: errors and warnings received while closed (existing `_unread`).

### 6.7 Status bar (`MainWindow.Panels.cs` `BuildStatusBar`)

Left: mode, notice, busy. Right: Grid snap (Ctrl+G), Object snap, units (click to switch), coordinates, zoom, ⚠ N badge (hidden when 0; click toggles bottom panel at Messages), Agent dot (only when the server is enabled; colour by state Off/Listening/Connected/Working; click opens the Agent tab).

### 6.8 Application menu ☰ (`MainWindow.Commands.cs` `AppMenuSpec`)

New, Open..., Save, Save As..., Recent Files ▸, ─, Import ▸ (DXF, Gerber, Mesh, Bitmap), Export ▸ (DXF, STL), Print..., ─, Edit ▸ (unchanged), View ▸ (Fit, Reset, Actual, Zoom In/Out, ─, display toggles, ─, Grid snap, Object snap, Perspective, Free View, ─, XY/XZ/YZ, ─, Toolpath View Filter, ─, Project panel, Properties panel, Messages panel), Tools ▸ (Options..., Libraries..., Speeds and Feeds..., Reload Post Processors, Browse System Folder, Save Settings, Save Settings On Exit, Clear Messages), Plugins ▸ (when any), Help ▸ (About), ─, Exit.

### 6.9 View context menu (`ShowContextMenu`)

- Design: Undo, Redo, ─, Delete, Select All, Select All On Layer, ─, Draw ▸, Modify ▸, Transform ▸, Combine ▸ (same specs as the stage menus), ─, View ▸.
- Machining: Undo, Redo, ─, Operation ▸, Holding Tabs ▸, Generate Toolpaths, ─, Select All, ─, View ▸.
- Preview & Export: Update Preview, Export G-code..., ─, View ▸.

### 6.10 Libraries window (new file `LibrariesWindow.cs`)

- Non-modal `Window`, one instance, owner = main window, 900x600, title "Libraries".
- Left: the system tree (`BuildSystemTree`, moved); right: `_systemGrid` (full `PropertyGrid` mode). Context menu of the tree unchanged.
- Opened by `tools.libraries` ("Libraries..."), ⚙ menu, Tool row "Manage..." (selects the tool library node).
- `tools.options` keeps its dialog.

### 6.11 Preview & Export stage (replaces `MainWindow.Output.cs`; new Core `Session/GcodePreview.cs`)

Core:
```csharp
// WHAT: The gcode result shown, simulated and exported in Preview & Export.
// HOW: Produced in memory from the current document; IsCurrent compares ContentRevision.
public sealed record GcodePreview(PostResult Result, int ContentRevision)
{
    public static GcodePreview Produce(Workspace ws) => new(ws.ProduceGcode(), ws.ContentRevision);
    public bool IsCurrent(Workspace ws) => ContentRevision == ws.ContentRevision;
}
```

App state: `_preview` (`GcodePreview?`), `_previewView` (Toolpaths | Simulation | G-code; session only), `_lastGcode` (existing).

Behavior:
1. Entering the stage: existing regeneration on entry; then, if MOPs exist and (`_preview` is null or not current), `UpdatePreview()`.
2. `UpdatePreview()`: regenerate toolpaths if `ContentRevision != _generatedRevision`; `_preview = GcodePreview.Produce(_ws)`; refresh the G-code text; if the Simulation view is active, rebuild the simulator from `_preview.Result.Text`.
3. Any content change inside the stage: chip "Out of date", Update enabled, Export disabled (tooltip "Update the preview first"). No automatic update (keeps simulation playback stable).
4. Views:
   - Toolpaths: the CAD viewport (locked).
   - Simulation: the existing simulator panel, built from `_preview.Result.Text` (no second `ProduceGcode`). Disabled when the stock is undefined, tooltip "Set the stock size in Machining > Setup". Its gcode list highlights the current line (unchanged).
   - G-code: read-only monospace text of `_preview.Result.Text`, filling the view area.
5. Export (`mach.produce`, Ctrl+W):
   - in Preview & Export with a current preview: resolve the destination (`GcodeDestination.Resolve`, ask if needed), write `_preview.Result.Text` with `GcodeProducer.Write`, set `_lastGcode`, log "Gcode written to ...";
   - from another stage: switch to Preview & Export (which updates the preview), then export as above.
6. Tree "Produce gcode" on a Part or MOP: unchanged (direct write of that scope; scope selector deferred).
7. `sim.open` ("Simulate"): switch to Preview & Export and select the Simulation view. Ctrl+D4 removed.
8. Leaving the stage: stop playback, show the CAD viewport.

### 6.12 Stage modes (`MainWindow.Commands.cs` `Blocked`, `MainWindow.Shell.cs` `SetWorkspace`)

- `CadLocked` = stage is `ws.machining` or `ws.output`.
- `Blocked(id)`: undo/redo blocked when `NextUndoScope/NextRedoScope != current stage id`; otherwise `WorkspaceOf(id) == "ws.design"` or `CadEditIds`.
- Blocked message: "Geometry locked · edit it in Design".
- Regeneration: unchanged rules, compared on `ContentRevision`.
- Drawing tools are sticky (unchanged); Esc and Select behavior unchanged.
- Selection is kept across stage switches (unchanged).

## 7. Behavior fixes

### 7.1 Revision split (`Workspace.cs`)

- Add `public int ContentRevision { get; private set; }`.
- `Touch()`: `Dirty = true; Revision++; ContentRevision++; Changed`.
- New `TouchView()`: `Dirty = true; Revision++; Changed` (display state is saved in the drawing file, so Dirty stays).
- `Replace`, `RunScripts`, `RunSelectedScripts`, `RunScriptFile`: increment both.
- `GenerateToolpaths`: `Revision++` only.
- New `SetView<T>(name, get, set, value)`: undoable like `Set`, ends with `TouchView()` (via a `Do` overload with a `view` flag).
- `PropertyRows` "Display" rows of the Drawing use `SetView`; `MainWindow.Toggle` calls `TouchView()`.
- App: `_generatedRevision`, auto-regeneration and gcode staleness compare `ContentRevision`; `ViewportControl` flat cache keeps `Revision`; `AgentSession` unchanged.
- Known limit: undo/redo of a display change goes through `AfterUndo` -> `Touch()` and marks the preview out of date (accepted).

### 7.2 Visibility vs inclusion (`Workspace.cs`)

- `ToggleVisible(nodes)`: Layer, EntityGroup (members), Entity -> `Visible`; one undo step.
- `ToggleEnabled(nodes)`: Part, Mop -> `Enabled`; one undo step.
- `edit.toggleVisible` (Space, "Hide/Show Selected") -> `ToggleVisible`.
- New `mach.toggleEnabled` ("Include/Exclude in Machining", no shortcut) -> `ToggleEnabled`; blocked nowhere (MOP/Part edit).

## 8. Command table changes (`MainWindow.*.cs`, `Icons.cs`)

| Change | Id | Title / shortcut |
|---|---|---|
| removed | `view.workspaceBar` | - |
| changed | `ws.output` | "Preview & Export workspace", Ctrl+3 |
| changed | `sim.open` | "Simulate" -> Preview & Export + Simulation view; no shortcut |
| changed | `mach.produce` | "Export G-code...", Ctrl+W, behavior 6.11 |
| changed | `mach.editGcode` | "Open G-code in Editor" |
| added | `mach.setup` | "Setup" |
| added | `mach.toggleEnabled` | "Include/Exclude in Machining" |
| added | `preview.update` | "Update Preview" |
| added | `preview.toolpaths`, `preview.simulation`, `preview.gcode` | "Preview: Toolpaths/Simulation/G-code" |
| added | `panel.project`, `panel.properties`, `panel.messages` | "Project Panel", "Properties Panel", "Messages Panel" (checked state) |
| added | `tools.libraries` | "Libraries..." |

Every new id needs an icon in `Icons.cs` (`Def` throws otherwise; `IconTests` checks). Translations fall back to English (no file changes needed).

## 9. Persistent state

Project status: development -> transform directly, no compatibility code.

`Options` (`src/CutSense.Core/Session/Options.cs`):
- remove: `ActivePanel`, `SidePanelWidth`, `InspectorOpen`, `InspectorHeight`, `ShowWorkspaceBar`;
- add: `ProjectPanelOpen` (true), `ProjectPanelWidth` (260), `PropertiesPanelOpen` (true), `PropertiesPanelWidth` (340), `MessagesOpen` (false), `MessagesHeight` (180);
- keep: `Toolboxes` (D4), `Theme`, window bounds, `ActiveWorkspace` (index 0..2 unchanged).

`ToolboxLayout.Defaults`: `ws.machining` = Profile, Pocket, Drill, Engrave, V-Carve, Generate Toolpaths (drop `tab.auto`); `ws.output` = empty.

User settings file `/home/marius/.config/CutSense/settings.json` (active system folder):
1. Back up to `/home/marius/.config/CutSense/settings.json.bak-2026-10-08` (outside version control).
2. Remove the 5 obsolete keys; add the 6 new keys with their defaults (use the old `SidePanelWidth` value for `PropertiesPanelWidth` if present); in `Toolboxes.ws.output` remove `mach.produce` (now the primary button).
3. Start the app once, verify the layout loads, then delete the backup.

Drawing files: no change.

## 10. Implementation tasks (in order)

Each task ends with its verification passing, `plan.md` / `active_task.md` updated and a commit.

### T1. Behavior fixes (Core + minimal App)
Files: `Workspace.cs`, `PropertyRows.cs`, `MainWindow.Commands.cs`, `MainWindow.axaml.cs`, `MainWindow.Shell.cs`, `MainWindow.Files.cs`, `MainWindow.Output.cs`, `DrawingTree.cs`, `MainWindow.Tree.cs`, tests.
Steps:
1. `ContentRevision`, `TouchView`, `SetView`, revision rules (7.1).
2. Display rows and `Toggle` use the view path.
3. Replace `Revision` by `ContentRevision` in `_generatedRevision`, auto-regeneration and gcode staleness.
4. Split `ToggleVisible` / `ToggleEnabled`; update callers; tree row checkbox for Parts/MOPs; context menu labels; `mach.toggleEnabled`.
Verify: new tests (section 11, T1 cases), full suite.

### T2. Shell layout
Files: `MainWindow.Shell.cs`, `MainWindow.Panels.cs`, `MainWindow.Tabs.cs` (deleted), `MainWindow.Toolbox.cs` (UI moved), new `MainWindow.StageBar.cs`, `MainWindow.Overlays.cs`, `MainWindow.Messages.cs`, `MainWindow.AgentPanel.cs`, new `LibrariesWindow.cs`, `MainWindow.Tools.cs`, `PropertyGrid.cs`, `Options.cs`, `ToolboxLayout.cs`, `Icons.cs`, `MainWindow.axaml.cs`, tests.
Steps:
1. Header with segmented stages, ◧ ◨, ⚙ menu; remove theme combo.
2. Body grid: Project | splitter | view column | splitter | Properties; bottom panel row; status bar. Narrow-window collapse rule.
3. Stage bar with stage definitions (6.2), pinned toolbox in `OverflowBar`, "+" picker and right-click edits moved from `Toolbox.cs`.
4. Remove tab strip, rail, Active Tool, workspace bar, floating toolbox, `FillAllTools`, `_lastCommand`.
5. Bottom panel (Messages | Agent), status badge and agent indicator, toast click.
6. Libraries window; `PropertyGrid` compact mode for Properties.
7. Options fields (section 9), `ToolboxLayout.Defaults`, new commands and icons, `AppMenuSpec`.
8. Transform the user settings file (section 9).
Verify: suite; Xvfb screenshots of each stage at 1280x820 and 1024x700 (empty document and a document with 2 MOPs); toolbox add/remove/move/reset by right click and "+"; settings saved and restored after restart.

### T3. Interaction
Files: `MainWindow.Overlays.cs`, `ViewportControl.cs`, `MopInspector.cs`, `MainWindow.Commands.cs`, `DrawingTree.cs`, new `PickSourcesTool` (Core `Session/EditTools.cs` or App), `Workspace.cs`, tests.
Steps:
1. View controls condensed (6.5).
2. HUD with icon, styled name, Polyline Close.
3. `mach.setup`; empty-selection Properties (6.4).
4. Geometry section, highlight, `PickSourcesTool`, `Workspace.SetMopSources`.
5. Holding Tabs menu enabling; stage-scoped view context menu (6.9).
6. `DrawingTree.FocusSection` on stage switch.
7. CAD lock in Preview & Export and generalised undo scope (6.12); blocked message text.
Verify: tests (T3 cases); manual check with Xvfb + xdotool: draw a polyline (HUD shows name and Close), edit MOP geometry by pick mode, undo it in Machining.

### T4. Preview & Export
Files: new Core `Session/GcodePreview.cs`, `MainWindow.Output.cs` -> `MainWindow.Preview.cs`, `MainWindow.Simulator.cs`, `MainWindow.Files.cs`, `MainWindow.StageBar.cs`, tests.
Steps: 6.11 items 1-8; remove `_gcodeText`, `_gcodeRevision`, old Output panel; simulator reads `_preview`.
Verify: tests (T4 cases); manual: produce preview, simulate, export, compare the exported file with the G-code view text (byte equal); change a MOP depth -> Out of date, Export disabled, Update -> enabled.

### T5. Full verification
`test-runner`: build, full test suite. Screenshots of the three stages in Dark, Warm, Cool. Review against the acceptance criteria (section 12).

### T6. Specifications
Update `specs/design/ui-workspace.md` (new layout, stages, stage bar, panels, preview), `specs/implemented/ui-shell.md` (delivered behavior, removed elements), `specs/implemented/cam-simulator.md` (entry via Preview), decision record `specs/decisions/2026-10-xx-ui-stages-stage-bar-preview-export.md`, `specs/specs.md`, `specs/project-context.md` (map line). Then delete this file or mark it superseded.

## 11. Test cases (derived from this design)

T1
- Display toggle (`TouchView`, Display row via `SetView`) -> `ContentRevision` unchanged, `Revision` changed, `Dirty` true.
- `GenerateToolpaths` -> `ContentRevision` unchanged.
- MOP property `Set` -> `ContentRevision` +1.
- `ToggleVisible([mop])` -> no change; `ToggleVisible([layer])` -> `Visible` toggled, undo restores.
- `ToggleEnabled([layer])` -> no change; `ToggleEnabled([part, mop])` -> `Enabled` toggled, one undo step.

T2
- `Options` JSON round trip with the new fields; old keys in a file are ignored.
- `ToolboxLayout` defaults per stage (updated `ToolboxLayoutTests`).
- Every command id has an icon (`IconTests`).
- `CommandSearch` path for a command in a stage menu is "Design > Draw" (existing ranking test adapted).

T3
- `SetMopSources(mop, entities)` -> `PrimitiveIds` equal entity ids; undo restores old ids and groups; `ContentRevision` +1.
- Undo scope: a step recorded in `ws.output` is undoable there; a Design step is not (generalised `UndoScopeTests`).

T4
- `GcodePreview.Produce` -> `IsCurrent` true; after a MOP change false; after a display toggle still true.
- Export of a preview writes exactly `Result.Text` (file content equals).

## 12. Acceptance criteria

1. Stage navigation is in the header in every window size and panel state.
2. Every command reachable before is reachable after (stage menu, menu, context menu or Ctrl+K); checked by comparing command ids against menus + search.
3. No Active Tool button; while a tool runs, the HUD names it and its button is checked; with no tool, nothing claims to be active.
4. Toolbox customization works per stage: add via "+", remove, move, reset; persisted across restarts.
5. Display toggles never mark gcode out of date and never trigger regeneration.
6. The eye never changes machining inclusion; the checkbox never changes visibility.
7. The exported file is byte-equal to the G-code view, and the simulation runs the same text.
8. Export is impossible while the preview is out of date.
9. Geometry cannot be modified in Machining or Preview & Export by any path; MOP/Part edits work.
10. All tests pass; screenshots of the three stages in the three themes show no clipped or overlapping controls at 1024x700.

## 13. Risks

- Narrow windows: two side panels plus a 480 px view need ~1100 px; below that Project collapses (rule in 6). Verified at 1024x700.
- `PickSourcesTool` must not disturb the tree/inspector sync; the inspector pin while the tool runs is the guard.
- Extending the CAD lock to Preview & Export changes the current Output contract (D12); recorded in the decision record.
- Plugins become blocked in locked stages (D16); acceptable since they may modify geometry.
