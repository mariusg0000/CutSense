# Plan: Configurable toolbox

Objective: the drawing-view overlay palette becomes a user-configurable toolbox (add, remove, reorder buttons; persistent; minimal default set). Every command stays reachable through an "All tools" dropdown. The workspace bars at the top become optional and are hidden by default, to free vertical space.

Status: APPROVED 2026-10-08 (go; decisions assumed 1..5 accepted). One git commit after each task. Previous plans (P1, UI redesign U1..U7, P3-1..P3-9) are complete; they remain in git history (`plan-specs-archive.md` holds the source coverage matrix).

## Working rules

- One commit per task; messages end with the attribution lines of the session.
- Order: Design (after go), Implement, Test from the acceptance criteria, then Specify.
- Tests: `export PATH=$HOME/.dotnet:$PATH`; `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1`, then grep `" error |Passed!|Failed|\[FAIL\]"`. GUI checks under Xvfb with `/tmp/claude-1000/gui/start.sh` and `shot.sh`.
- KISS; English code, docs, commits; `WHAT:`/`HOW:` headers on new files; no migration code (development status).
- Never `pkill -f CamAll.App`.
- Task boundary compaction between tasks (write `need_compaction.md`, end the turn with "need compaction"; commit with `git add -A ':!need_compaction.md'`).

## Decisions assumed (confirm or change at the go)

1. One toolbox for all workspaces, not one per workspace.
2. "Edit" means add, remove, reorder. No custom icon or label (the icon comes from the command definition, `Def()` requires one).
3. Reordering by context menu (Move up / Move down), not drag and drop.
4. The workspace bar is hidden by default and toggled by a persistent setting; the Design / Machining / Output tabs stay in the header.
5. Default set (13): `draw.polyline`, `draw.rectangle`, `draw.circle`, `draw.arc`, `draw.line`, `draw.text`, `tx.move`, `tx.rotate`, `sh.offset`, `mop.Profile`, `mop.Pocket`, `mop.Drill`, `mach.generate`.

## Findings (current code)

- Overlay palette: `MainWindow.Overlays.cs`, static `PaletteTools` (9 draw commands), built by `Floating(...)` with `CommandButton(id)`; buttons are not focusable.
- Workspace bars: `MainWindow.Shell.cs`, static `Workspaces` (id, title, `Group[]` with command ids and `Sub` drop-downs); `BuildWorkspaceBar`, `SetWorkspace`, `_barHost`.
- Button state (enabled, checked) is refreshed by `RefreshBar` over `_barButtons` (list of button and command id); `CommandButton` appends to it, nothing removes entries.
- `DropButton(Sub)` and `ToMenuItem(Sub)` already turn a `Sub` into menu items; `RefreshMenu` refreshes enabled and checked state when a flyout opens.
- Persistent window layout lives in `Options` (`ActiveWorkspace`, `ActivePanel`, panel widths), written back by `StorePanelState`.
- `CommandSearch` (Core) filters `CommandEntry` lists by title and workspace path; usable for the command picker.
- Plugin commands are added to the last workspace as a "Plugins" group; ids can disappear between runs.

## Tasks

| # | Task | Status |
|---|------|--------|
| T0 | Design | done |
| T1 | Toolbox model and persistence (Core) | pending |
| T2 | Overlay from the list, All tools dropdown, workspace bar toggle | pending |
| T3 | Edit mode: picker, remove, move, reset | pending |
| T4 | Specify | pending |

### T0 Design

- Skill: load `specs`. Add requirement "Configurable toolbox" with progress `[ ]` and approval status to `specs/design/ui-workspace.md` (Main window layout item 5 and a new requirement). Description, acceptance and rationale as in this plan (rationale: the bars use much vertical space and many commands are rarely used; the user keeps only the commands they need within reach).
- Acceptance (design): default set shown on first start; add, remove, move and reset persist across restart; every command is reachable from the dropdown; the toolbox stays inside the view and never exceeds the view height; hiding the bar frees its height.
- Verify: links and index (`specs/specs.md` description of `ui-workspace.md` unchanged unless needed).
- Commit: design only.

### T1 Toolbox model and persistence (Core)

- Files: new `src/CamAll.Core/Session/ToolboxLayout.cs`; `src/CamAll.Core/Session/Options.cs`; new `tests/CamAll.Tests/ToolboxLayoutTests.cs`.
- Design: `ToolboxLayout` holds an ordered list of command ids; static `Default`; `Add(id)` (ignored when present), `Remove(id)`, `Move(id, delta)` (clamped at the ends), `Reset()`. Pure logic, no UI.
- `Options.Toolbox` (`List<string>`, default = `ToolboxLayout.Default`) and `Options.ShowWorkspaceBar` (bool, default false), saved with the other layout fields and hidden from the options panel like `ActivePanel`.
- Tests (from the design acceptance): default has 13 ids; `Add` appends once; `Remove` of an unknown id is a no-op; `Move` up at the top and down at the bottom keep the order; `Reset` restores the default; Options save and load round-trip keeps order and `ShowWorkspaceBar`.
- Verify: full test run passes.

### T2 Overlay from the list, All tools dropdown, workspace bar toggle

- Files: `MainWindow.Overlays.cs` (replace `PaletteTools` by `_options.Toolbox`), `MainWindow.Shell.cs` (bar visibility, rebuild support), `MainWindow.Commands.cs` (new command `view.workspaceBar`, with icon), `MainWindow.Panels.cs` (`StorePanelState` unchanged unless needed).
- Steps:
  1. `BuildToolbox()` builds the vertical stack from the options list; ids missing from the command table are skipped. `RebuildToolbox()` removes the old buttons from `_barButtons` first, then rebuilds, then calls `RefreshBar`.
  2. Last button "All tools" opens a `MenuFlyout` built from `Workspaces` (workspace, then group, then commands and `Sub` entries) with `ToMenuItem`, `RefreshMenu` on opening; plugin commands appear under a Plugins entry.
  3. Layout: a column that wraps into a second column when the view is too short (use the view height; no scrolling).
  4. `view.workspaceBar` toggle (check state = `ShowWorkspaceBar`) shows or hides `_barHost`; the header tabs stay. Also reachable from the application menu.
- Tests: unit tests for anything pure (none expected beyond T1); GUI check by Xvfb screenshots: default toolbox, dropdown open, bar hidden and shown.
- Verify: tests pass; screenshots; startup does not throw (duplicate shortcut check runs in `Def()`).

### T3 Edit mode: picker, remove, move, reset

- Files: new `src/CamAll.App/MainWindow.Toolbox.cs`; `MainWindow.Overlays.cs` hooks.
- Steps:
  1. Dropdown entry "Customize toolbox..." toggles edit mode; in edit mode a "+" button is shown at the end of the toolbox and the buttons show a small marker.
  2. "+" opens a picker flyout: a search field (reuses `CommandSearch.Find` over the command table) and the result list; choosing an entry calls `Add` and rebuilds.
  3. Right click on a toolbox button (always, not only in edit mode): menu Remove, Move up, Move down, Reset toolbox. Each action calls the model, stores to `Options`, rebuilds.
  4. Changes are saved with the other options (existing save path); the toolbox is saved when the window closes and after each change if the options file is written then (use the existing mechanism, no new file).
- Tests: model behaviour is covered by T1; GUI check by screenshots (edit mode, picker, context menu) and a restart round trip: add a command, close, start, confirm it is present.
- Verify: tests pass; screenshots.

### T4 Specify

- Update `specs/implemented/ui-shell.md` (toolbox, All tools dropdown, workspace bar toggle, edit actions and persistence; known limits: no drag and drop, no custom icon or label, one toolbox for all workspaces).
- Mark the requirement `[X]` in `specs/design/ui-workspace.md` with the Implemented link; update `specs/specs.md` description if needed; add a decision record only if a significant choice came up (otherwise none); `specs/project-context.md` is unchanged unless the orientation changed.
- Verify: full tests pass; links and index checked; set `active_task.md` to `Status: completed`.

## Dependencies

T0 -> T1 -> T2 -> T3 -> T4.

## Out of scope

- Toolbox per workspace, drag and drop, custom icons or labels, configuring the view-controls overlay (top right), importing or exporting the toolbox.
