# Plan: UI stages redesign

Objective: new main window layout (stages, stage bar with customizable toolbox, Project/Properties panels, Preview & Export). Design: `specs/design/ui-stages.md`. Detailed element/file/test specification: `new_gui.md` (section numbers below refer to it). Approved 2026-10-08 ("go").

Env: `export PATH=$PATH:~/.dotnet DOTNET_ROOT=~/.dotnet`; never `pkill -f`. Project Status development (transform persistent state directly, no compatibility code). Screenshots: Xvfb :77 + `dotnet <build>/CutSense.App.dll --system <scratch sys> <file>`; use a scratch system folder, never the user's. Build output to scratchpad (`-o`). `malz_cad6.pdf` stays untracked.

Order: T1 -> T2 -> T3 -> T4 -> T5 -> T6. Each task: implement, tests (delegate full suite to `test-runner`), update `plan.md` and `active_task.md`, commit, then compaction (`need_compaction.md`).

## T1 Behavior fixes  [X]
Scope: new_gui.md 7.1, 7.2, T1 steps. Files: `Workspace.cs`, `PropertyRows.cs`, `MainWindow.Commands.cs`, `MainWindow.axaml.cs`, `MainWindow.Shell.cs`, `MainWindow.Files.cs`, `MainWindow.Output.cs`, `DrawingTree.cs`, `MainWindow.Tree.cs`, tests.
1. `ContentRevision`; `Touch()` bumps both; `TouchView()` and `SetView` bump `Revision` only; `Replace`, `RunScripts*`: both; `GenerateToolpaths`: `Revision` only.
2. Drawing Display rows use `SetView`; `MainWindow.Toggle` uses `TouchView`.
3. `_generatedRevision`, auto-regeneration, gcode staleness compare `ContentRevision`.
4. Split `ToggleVisible` (Layer, group, Entity) / `ToggleEnabled` (Part, Mop); callers; tree: eye = visibility, checkbox = Include in machining (Parts, MOPs); menu labels "Exclude from / Include in machining"; command `mach.toggleEnabled` (+icon); `edit.toggleVisible` -> `ToggleVisible`.
Tests (new_gui.md section 11, T1). Verify: full suite.

## T2 Shell layout  [X]
Scope: new_gui.md 4, 5, 6.1 to 6.3, 6.6 to 6.8, 6.10, 9, T2 steps.
1. Header: segmented stages, project/properties toggles, settings menu; theme combo out.
2. Body grid Project | view | Properties, bottom panel row, status bar (Grid snap / Object snap, badges); narrow-window collapse.
3. New `MainWindow.StageBar.cs`: stage menus (6.2 definitions), pinned toolbox in `OverflowBar`, "+" picker and right-click edits (moved from `Toolbox.cs`); delete `Tabs.cs`, rail, Active Tool, workspace bar, floating toolbox, `FillAllTools`, `_lastCommand`.
4. Bottom panel Messages | Agent; toast click opens it.
5. `LibrariesWindow.cs`; `PropertyGrid` compact mode for Properties.
6. `Options` fields and `ToolboxLayout.Defaults` per new_gui.md section 9; new commands and icons; `AppMenuSpec`.
7. Transform `/home/marius/.config/CutSense/settings.json` (backup `.bak-2026-10-08` first; remove 5 old keys, add 6 new, drop `mach.produce` from the output toolbox; delete backup after the app loads it).
Verify: suite; Xvfb screenshots of each stage at 1280x820 and 1024x700 (empty and with 2 MOPs); toolbox add/remove/move/reset; options restored after restart.
Delivered notes: `mach.setup` command defined in T2 (selects the Machining node); MOP "Manage..." link to Libraries not done (add in T3 with the MopInspector work); Preview & Export bar is interim (Simulate, Open G-code in Editor, Export G-code) until T4; screenshots checked with empty documents only (no sample file with MOPs available, check again in T3/T5).

## T3 Interaction  [X]
Scope: new_gui.md 6.4, 6.5, 6.9, 6.12, T3 steps.
1. View controls: Fit, View, Free View, Display.
2. HUD: icon, styled tool name, Polyline Close.
3. `mach.setup`; empty-selection Properties.
4. MOP Geometry section, view highlight, `PickSourcesTool`, `Workspace.SetMopSources` (one undo step).
5. Holding Tabs menu enabling; stage-scoped view context menu; `DrawingTree.FocusSection`.
6. CAD lock in Preview & Export; undo scope = current stage id; message "Geometry locked · edit it in Design".
Verify: tests (T3 cases); Xvfb + xdotool: draw a polyline (HUD), edit MOP geometry, undo in Machining.
Delivered notes: pick mode toggles by click only (window selection not added); `SetMopSources` stores wholly picked groups as group sources; HUD is two rows (prompt, then input and buttons); submenus are disabled when all their commands are disabled; Preview & Export context menu is interim (Simulate, Export) until T4 adds Update Preview; `/tmp` sample doc `two.cts` was a scratchpad file (2 MOPs).

## T4 Preview & Export  [X]
Scope: new_gui.md 6.11, T4 steps. New Core `Session/GcodePreview.cs`; `MainWindow.Output.cs` -> `MainWindow.Preview.cs`; `MainWindow.Simulator.cs`, `MainWindow.Files.cs`, stage bar.
Steps: preview entry/update, three views, simulator from the preview text, export writes exactly the preview, Export disabled when out of date, `sim.open` switches stage; remove old Output panel and `_gcodeText`/`_gcodeRevision`.
Verify: tests (T4 cases); exported file byte-equal to the G-code view; MOP change -> Out of date, Export disabled, Update re-enables.
Delivered notes: views and Update are commands (`out.toolpaths`, `out.gcode`, `out.update`, with `sim.open` as Simulation) in the stage bar and the view context menu; the "Preview out of date" chip is the status-bar notice; opening a file while in the stage refreshes the preview; tree "Produce gcode" on Part/MOP unchanged; `Button.primary:disabled` style added. Screenshots checked at 1280x820 (Toolpaths, G-code, out-of-date, update); Simulation needs a stock (warning shown without one).

## T5 Full verification  [X]
`test-runner`: build + full suite. Screenshots of three stages in Dark, Warm, Cool at 1024x700. Check acceptance criteria (new_gui.md 12): command reachability by comparing ids against menus and search.
Delivered notes: suite 662 pass; all 3 stages screenshotted in Dark/Warm/Cool at 1024x700 (Project panel auto-collapsed at that width, by design); search lists every command in `_cmds` (91 ids), so all are reachable.

## T6 Specifications  [X]
Delivered: `ui-workspace.md` marked superseded, `ui-stages.md` all `[X]`, `ui-shell.md` rewritten, `cam-simulator.md` updated, decision 2026-10-08-2800, `specs.md`, `project-context.md`, `new_gui.md` deleted (references to it above are historical).
Original scope: update `ui-workspace.md` (mark superseded requirements), `ui-stages.md` marks `[X]`, `implemented/ui-shell.md`, `implemented/cam-simulator.md`, decision record, `specs.md`, `project-context.md` map line; delete `new_gui.md`.

## Process
Task close: checks pass, update plan.md and active_task.md, commit on main (no push). After T6 set `Status: completed`.
