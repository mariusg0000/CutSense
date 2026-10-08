# Plan: Workspace modes (Design, Machining, Output)

Objective: the header tabs become real working modes. Each tab has its own toolbox and command set. In Machining the CAD geometry is locked: it can be selected but not modified. Toolpaths regenerate when Machining (or Output) is entered. Output keeps the last produced gcode and says when it is out of date. The tabs move from the header into a strip above the left panel, next to an "Active Tool" button whose menu runs any valid command once. The simulator is postponed.

Status: APPROVED 2026-10-08 (go; decisions 1..12 and assumptions A..D agreed). One git commit after each task. The previous plan (configurable toolbox T0..T4) is complete and kept in git history.

## Working rules

- One commit per task; messages end with the attribution lines of the session.
- Order: Design (after go), Implement, Test from the acceptance criteria, then Specify.
- Tests: `export PATH=$HOME/.dotnet:$PATH`; `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1`, then grep `" error |Passed!|Failed|\[FAIL\]"`. GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`.
- KISS; English code, docs, commits; `WHAT:`/`HOW:` headers on new files; no migration code (development status).
- Never `pkill -f CamAll.App`. Do not commit `malz_cad6.pdf`.
- Task boundary compaction between tasks (write `need_compaction.md`, end the turn with "need compaction"; commit with `git add -A ':!need_compaction.md' ':!malz_cad6.pdf'`).

## Decisions (agreed 2026-10-08)

1. Tabs stay: Design = CAD, Machining = CAM, Output = gcode and export. The simulator is postponed (later a separate tab).
2. One toolbox per tab (3 toolboxes). The "+" picker and the All tools dropdown of a tab list only that tab's commands plus the neutral commands (application commands that belong to no workspace: file, edit, view, tools, help). CAD commands never appear in the Machining toolbox and the reverse.
3. CAD lock in Machining: selection, zoom and pan are allowed; every CAD modification is blocked (Design commands, draw tools, Inspector edits of entities, double-click entity edit, dragging points, cut, paste, delete of entities). MOP, Part and holding-tab edits are allowed; Delete still removes MOPs and Parts.
4. Undo in Machining: allowed only when the last undo step was recorded in Machining (so Machining never undoes a CAD change). Redo follows the same rule. In Design and Output undo is unrestricted.
5. Regeneration: no automatic regeneration while in Design. Entering Machining or Output regenerates when the document changed since the last generation and MOPs exist. Inside Machining the existing debounced auto-regeneration (option `AutoRegenerateToolpaths`) stays.
6. Output keeps the last produced gcode (text and document revision). When the document changed afterwards, a message says the gcode is out of date; Produce stays available.
7. Deferred to the end (not in this plan): what happens to a MOP whose referenced entity was deleted in Design.
8. Tab strip: the Design, Machining, Output tabs leave the header (its second row disappears) and become a strip above the left area (rail + side panel), stretched over its full width; each tab is a rectangular button with icon above text. The Sim tab is added later with the simulator, not as a disabled placeholder.
9. Active Tool: a button right of the tabs, same shape and size; label "Active Tool" on top, icon and title of the active command below. It shows the last command used from any source (toolbox, menu, Ctrl+K, shortcut), remembered per tab, and is highlighted while that tool runs. A click opens a menu with the current tab's commands plus the neutral ones; choosing one runs it once without adding it to the toolbox.
10. The All tools button leaves the toolbox; the Active Tool menu replaces it. The toolbox keeps the user's buttons and "+".
11. When the side panel is hidden (rail toggle or narrow window), the tabs and Active Tool move into the rail as icon-only buttons, stacked at the top. The side panel gets a minimum width of 260 px; text that does not fit ends with an ellipsis.
12. The optional workspace bar stays below the header, full width, following the active tab.

## Assumptions (confirmed 2026-10-08)

- A. Default toolboxes:
  - Design (10): `draw.polyline`, `draw.rectangle`, `draw.circle`, `draw.arc`, `draw.line`, `draw.text`, `tx.move`, `tx.rotate`, `sh.offset`, `sh.join`.
  - Machining (7): `mop.Profile`, `mop.Pocket`, `mop.Drill`, `mop.Engrave`, `mop.VCarve`, `tab.auto`, `mach.generate`.
  - Output (3): `mach.produce`, `mach.editGcode`, `file.exportDxf`.
- B. Output view: the drawing view stays (it shows the toolpaths); a gcode panel is docked under it, visible only in Output: a status line ("Up to date" / "Out of date, produce again"), the Produce button, and the last gcode as read-only monospace text. Editing stays in the existing Edit Gcode dialog.
- C. Toolpaths drawn while in Design are the last generated ones (they may be stale until Machining is entered); no extra marker.
- D. A blocked command gives a short status-bar message "Not available in Machining (CAD is locked)"; CAD buttons are shown disabled.

## Findings (current code)

- Tabs only swap the workspace bar: `SetWorkspace` in `MainWindow.Shell.cs`; `_workspace` index; static `Workspaces` (id, title, groups) classifies commands; `PathOf(id)` gives the workspace or the application area.
- Toolbox: `Options.Toolbox` (`List<string>`), `ToolboxLayout` (Core) with one `Default`; UI in `MainWindow.Overlays.cs` (`FillToolbox`, `AllToolsButton`) and `MainWindow.Toolbox.cs` (picker, right-click menu).
- Regeneration: `OnChanged` and `_regenerate` timer, `RegenerateNow`, `_generatedRevision`, `_stale` in `MainWindow.axaml.cs`.
- Gcode: `ProduceGcode` in `MainWindow.Files.cs` writes a file; `Workspace.ProduceGcode` returns a `PostResult`; no in-app gcode state.
- Undo: `UndoStack` (Core) holds named commands with no scope; `Workspace.Do`, `UndoLast`, `RedoLast`.
- CAD edit paths outside `Run(id)`: `EditEntity` and `DeleteSelection` (`MainWindow.Commands.cs`), Inspector (`MainWindow.Panels.cs`, `PropertyGrid.cs`), view context menu (`ShowContextMenu`), draw tools and point dragging in the viewport.
- Existing options files in the system folder contain the obsolete key `Toolbox`.

## Tasks

| # | Task | Status |
|---|------|--------|
| T0 | Design | done |
| T1 | Core: toolbox per workspace, undo scope | pending |
| T2 | UI: three toolboxes, filtered picker and All tools | pending |
| T3 | Tab strip and Active Tool | pending |
| T4 | CAD lock and undo rule in Machining | pending |
| T5 | Regeneration on entering Machining or Output | pending |
| T6 | Output gcode panel and out-of-date state | pending |
| T7 | Specify | pending |

### T0 Design

- Skill: load `specs`. In `specs/design/ui-workspace.md`:
  - Change "Configurable toolbox" to one toolbox per tab with filtered picker and dropdown (progress back to `[~]`: one toolbox delivered, per-tab pending).
  - New requirement "Workspace modes" `[ ]`: decisions 2..6, assumptions B..D, acceptance below.
  - New requirement "Tab strip and Active Tool" `[ ]`: decisions 8..12; update Main window layout items 1, 2 and 5.
- Rationale to record: the tab strip frees a full-width header row; Active Tool lets a rarely used command run once without changing the toolbox; the tab matches the task (drawing, machining, output), so the tools shown fit it; locking CAD in Machining protects the geometry that MOPs and toolpaths reference; regenerating on entry keeps Design edits fast and Machining always current; the out-of-date notice prevents sending old gcode to the machine.
- Acceptance (design): each tab shows its own default toolbox; the picker of a tab never lists another tab's commands; in Machining no CAD change is possible by any path while selection works; Undo in Machining never reverts a CAD change; after a Design edit, entering Machining shows regenerated toolpaths; Output shows "Out of date" after any change following the last Produce; the header has one row; Active Tool shows the last command per tab and its menu runs any valid command; with the side panel hidden the tabs stay reachable in the rail.
- Commit: design only.

### T1 Core: toolbox per workspace, undo scope

- Files: `src/CamAll.Core/Session/ToolboxLayout.cs`, `src/CamAll.Core/Session/Options.cs`, `src/CamAll.Core/Model/UndoStack.cs`, `tests/CamAll.Tests/ToolboxLayoutTests.cs`, new tests in an existing undo test file.
- Toolbox:
  - `ToolboxLayout.Defaults`: `Dictionary<string, string[]>` keyed by workspace id (`ws.design`, `ws.machining`, `ws.output`), contents as assumption A. `Default` is removed.
  - `Reset(ids, workspaceId)` restores that workspace's default.
  - `Options.Toolbox` is replaced by `Options.Toolboxes` (`Dictionary<string, List<string>>`, initialised from `Defaults`).
- Undo scope:
  - `UndoStack.Scope` (string, set by the UI on tab change); each command stores the scope current at `Execute`.
  - `NextUndoScope` and `NextRedoScope` (null when empty).
- Persistent state: back up the options file of the system folder and remove the obsolete `Toolbox` key (no compatibility code).
- Tests: each workspace default; `Reset` per workspace; options round trip keeps the three lists; undo records the scope at `Execute`; scopes follow undo and redo; scope is kept after redo.
- Verify: full test run passes.

### T2 UI: three toolboxes, filtered picker and All tools

- Files: `MainWindow.Overlays.cs`, `MainWindow.Toolbox.cs`, `MainWindow.Shell.cs`.
- Steps:
  1. `WorkspaceOf(id)`: the workspace id of a command from `Workspaces`, or null for neutral commands (same source as `PathOf`).
  2. The toolbox shows `_options.Toolboxes[current workspace id]`; `SetWorkspace` calls `RebuildToolbox`.
  3. Picker: candidates are commands whose `WorkspaceOf` is the current workspace or null.
  4. All tools: only the current workspace's groups (plus Plugins on the last workspace), then the application menus.
  5. Right-click actions and Reset act on the current workspace's list.
- Tests: GUI by screenshots: the toolbox changes on each tab; the picker in Machining has no `draw.*`; the picker in Design has no `mop.*`; restart keeps a change per tab.
- Verify: tests pass; screenshots.

### T3 Tab strip and Active Tool

- Files: `MainWindow.Shell.cs` (remove the header tab row, `SetWorkspace`), `MainWindow.Panels.cs` (strip above the left area, rail fallback, side panel minimum width), `MainWindow.Overlays.cs` (remove `AllToolsButton` from the toolbox; reuse its menu builder), `MainWindow.Commands.cs` (`Run` records the last command per tab), `Icons.cs` (tab icons if missing).
- Steps:
  1. Strip: a row above rail + side panel, a `UniformGrid` of rectangular buttons (icon above text, text with ellipsis): one per workspace, then Active Tool; the checked tab follows `SetWorkspace`; Ctrl+1..3 unchanged.
  2. Active Tool: top text "Active Tool", below the icon and short title of `_lastCommand[workspace]` (empty icon and "None" before the first use); `Run(id)` stores the id for the current tab, except the workspace switch and search commands; highlighted while `_view.Tool` belongs to that command.
  3. Click on Active Tool opens the menu now built by `AllToolsButton` (current tab's groups, Plugins, application menus), with `RefreshMenu` on opening; `AllToolsButton` is removed from the toolbox.
  4. Side panel hidden: the strip is hidden and the rail shows the tab icons and the Active Tool icon at the top (tooltips with the titles); shown again with the side panel.
  5. Side panel minimum width 260 px (splitter and `Options.SidePanelWidth` clamp).
- Tests: GUI by screenshots: header has one row; strip with three tabs and Active Tool over the left panel; after drawing a circle Active Tool shows Circle in Design, and after switching to Machining it shows that tab's last command; the menu runs Save without adding it to the toolbox; with the side panel hidden the tabs are in the rail and switch workspaces.
- Verify: tests pass; screenshots.

### T4 CAD lock and undo rule in Machining

- Files: `MainWindow.Commands.cs`, `MainWindow.Shell.cs`, `MainWindow.Panels.cs` and/or `PropertyGrid.cs`, the viewport file that runs tools and point dragging, `MainWindow.axaml.cs`.
- Steps:
  1. `CadLocked` = current workspace is Machining.
  2. `Run(id)`: a command with `WorkspaceOf(id) == ws.design` is refused when `CadLocked` (status message, assumption D); bar, toolbox and menu items of those commands show disabled through the existing `Enabled` refresh.
  3. `edit.cut`, `edit.paste`, `edit.delete` on entities, `EditEntity` (double-click), the view context menu entries that modify entities, draw tools and point dragging are blocked when `CadLocked`; `edit.delete` still removes MOPs and Parts.
  4. Inspector: rows of entities and layers are read-only when `CadLocked`; MOP and Part rows stay editable.
  5. `SetWorkspace` sets `UndoStack.Scope` to the workspace id; in Machining `edit.undo` is enabled only when `NextUndoScope == ws.machining`, `edit.redo` only when `NextRedoScope == ws.machining`.
- Tests: Core undo scope is covered by T1; GUI check: in Machining, Move, Delete of an entity, draw tool, double-click and Inspector edit change nothing; Undo is disabled after a Design change and enabled after a MOP change; selection still works.
- Verify: tests pass; screenshots.

### T5 Regeneration on entering Machining or Output

- Files: `MainWindow.axaml.cs`, `MainWindow.Shell.cs`.
- Steps:
  1. `OnChanged`: the debounced auto-regeneration runs only in Machining; elsewhere the change only marks toolpaths stale.
  2. `SetWorkspace` to Machining or Output: if MOPs exist and `_ws.Revision != _generatedRevision`, call `RegenerateNow()`.
- Tests: GUI check: edit a profiled shape in Design (toolpath unchanged), switch to Machining (toolpath follows the new shape).
- Verify: tests pass; screenshots.

### T6 Output gcode panel and out-of-date state

- Files: `MainWindow.Files.cs` (`ProduceGcode` stores the text and `_ws.Revision`), new `src/CamAll.App/MainWindow.Output.cs` (panel), `MainWindow.Shell.cs` (show the panel only in Output).
- Steps:
  1. `_gcodeText`, `_gcodeRevision` set after a successful Produce.
  2. Panel under the view (assumption B): status line, Produce button, read-only gcode text; "Out of date" when `_ws.Revision != _gcodeRevision`, "No gcode produced yet" before the first Produce; updated on `OnChanged` and on Produce.
  3. Entering Output with out-of-date gcode also logs one info message.
  4. The produced gcode is session state only (not saved in the drawing file).
- Tests: GUI check: Produce shows the text and "Up to date"; a Design edit then Output shows "Out of date"; Produce again restores "Up to date".
- Verify: tests pass; screenshots.

### T7 Specify

- Update `specs/implemented/ui-shell.md` (toolbox per tab, tab strip and Active Tool, workspace modes, CAD lock, undo rule, regeneration on entry, Output panel; limits).
- Mark the requirements `[X]` in `specs/design/ui-workspace.md` with Implemented links; update `specs/specs.md` and `specs/project-context.md` if the orientation changed; decision record for the workspace modes (CAD lock, undo scope, regeneration on entry).
- Verify: full tests pass; links and index checked; set `active_task.md` to `Status: completed`.

## Dependencies

T0 -> T1 -> T2 -> T3 -> T4 -> T5 -> T6 -> T7.

## Out of scope

- Simulator (later, separate tab). MOPs with a deleted entity (decision 7). Separate undo stacks. Saving the produced gcode in the drawing file. Drag and drop in the toolbox.
