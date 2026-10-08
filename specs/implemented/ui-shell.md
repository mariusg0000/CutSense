# UI shell, panels and themes

WHAT: The delivered main window: header, tab strip with Active Tool, workspace modes, workspace bars, command search, activity rail with Browser, Libraries and Messages panels, Inspector, segmented status bar, view overlays (per-tab toolbox, view controls, command HUD), Output gcode panel, toasts, common dialog frame, and the three themes Dark, Warm and Cool.
HOW: UI is built in code (no MVVM), split into `MainWindow.*.cs` partial files by area. Colours are tokens: Core `Palette` holds one token set per theme, `Theme.cs` turns it into Avalonia resources at runtime, and controls bind to them with `Use(property, "Token")`. Every command is declared once with `Def()` (id, title, shortcut, icon, workspace group); the workspace bars, Ctrl+K search, menu and shortcuts all read that table.

## Scope

Replaces the layout part of [ui-config-app.md](ui-config-app.md) (menu bar, toolbar, fixed tabs). Delivered: all requirements of [ui-theme.md](../design/ui-theme.md) and of [ui-workspace.md](../design/ui-workspace.md) except localisation, the help/update check, and the keyboard items listed under Limits.

## Behavior and Contracts

- **Themes:** `Options.Theme` (Dark default) switches at runtime from the header switch or Options and is persisted; view colour options are nullable (null = token of the theme). A unit test checks the token set per theme and the WCAG contrast of the text/surface pairs.
- **Header and workspaces:** the header is one row: application menu, undo/redo/save, document name, Ctrl+K search field and theme switch. The workspace bar (optional) shows the grouped, labelled buttons of the active tab (Ctrl+1..3); whole groups collapse into an overflow button when the window is narrow.
- **Tab strip and Active Tool:** the tabs Design, Machining, Output (icon above text) and the **Active Tool** button form a strip above the rail and side panel. Active Tool shows the last command run from any source, remembered per tab and highlighted while it runs; its menu lists the current tab's commands plus the neutral ones (file, edit, view, tools, help) and runs the choice once without touching the toolbox. With the side panel hidden the same buttons appear as icons at the top of the rail. `src/CamAll.App/MainWindow.Tabs.cs`.
- **Command search:** pure ranking function in Core (`CommandSearch`) over title and workspace path, with recent commands first.
- **Panels:** activity rail toggles Browser, Libraries and Messages; the Inspector shows the selection (header, filter, A-Z, Basic/Advanced, collapsible categories, Default/Auto/Value state with reset and inherited-style hint, inline errors, common rows of a multi-selection, help area). Panel widths and states are persisted in `Options`; the Inspector, then the side panel, hide when the view would drop below 480 px.
- **Status bar:** message, busy indicator, Grid and Snap toggles, units, coordinates, zoom.
- **View overlays:** toolbox (left, see below), view controls (top right), command HUD with prompt, coordinate field, Finish and Cancel while a tool runs; overlay buttons are not focusable so the view keeps focus.
- **Toolbox:** the left overlay lists the command ids of the current tab in `Options.Toolboxes` (defaults: Design 10, Machining 7, Output 3), wrapping into a second column when the view is short; ids that no longer exist are skipped. The always-visible **+** button opens a picker (search via `CommandSearch`) that lists only the current tab's commands plus the neutral ones and appends the choice; a right click on any button gives Remove, Move up, Move down, Reset toolbox (the current tab's list). The lists are saved with the other options on exit (`SaveSettingsOnExit`). Model: `src/CamAll.Core/Session/ToolboxLayout.cs`.
- **Workspace modes:** in Machining the CAD is locked: selection, zoom and pan work, every entity modification is blocked on all paths (commands, drawing tools, Inspector edits, entity double-click, point dragging, cut, paste, delete of entities); MOP, Part and holding-tab edits and Delete of MOPs and Parts stay allowed. CAD buttons are disabled and a blocked command writes "Not available in Machining (CAD is locked)" to the status bar. Undo and Redo in Machining apply only to steps recorded in Machining (`UndoStack` scope), so Machining never reverts a CAD change; in Design and Output they are unrestricted.
- **Regeneration:** none while in Design (toolpaths shown there may be stale, unmarked). Entering Machining or Output regenerates when the document changed since the last generation and MOPs exist; inside Machining the debounced auto-regeneration (`AutoRegenerateToolpaths`) stays.
- **Output panel:** docked under the view, visible only in Output (`src/CamAll.App/MainWindow.Output.cs`): a Produce gcode button, a status line ("No gcode produced yet", "Up to date", "Out of date: the drawing changed since Produce") and the last produced gcode as read-only monospace text. The text and the document revision it came from are kept in memory; any later change makes it out of date, and entering Output with out-of-date gcode logs an info message. Editing stays in the Edit Gcode dialog.
- **Workspace bar:** hidden by default; the command "Workspace bar" toggles it and `Options.ShowWorkspaceBar` persists it; the tabs stay in the tab strip.
- **Messages:** panel with severity toggles, Copy, Clear; toasts for warnings (6 s) and errors (until closed, max 4); rail badge counts unread errors and warnings.
- **Dialogs:** `Dialogs.Frame` gives every dialog the same layout; Enter runs the primary button (not in multi-line fields), Esc cancels.

- **Localisation:** the `Language` option (restart) selects `translations/<Language>.json` in the system folder, an object {English text: translation}; command titles, menu and group names use it, missing keys or files fall back to English with a message. The Download Translations command is not delivered (no network access). `src/CamAll.Core/Session/Translations.cs`.

## Integration and Constraints

- Core has no UI dependency: palette, command search, property rows (filter, multi-selection merge) and options are unit tested; the window itself is verified by Xvfb screenshots.
- Limits: header is a row inside the window with native decorations; overflow collapses whole groups; search has no synonyms; the Libraries tree has no icons and Materials/Machine Definitions are empty reserved nodes; Ctrl+Tab focus toggle, F1 help, drag reorder of Browser nodes beyond MOPs and an in-app shortcut editor are not delivered (remapping is by editing `shortcuts.json` in the system folder, written by Save Shortcuts File, applied at start; `src/CamAll.Core/Session/ShortcutFile.cs`); the busy indicator reflects the debounce, not generation (which is synchronous).
- Toolbox limits: no drag and drop, no custom icon or label, there is no edit mode. The produced gcode is not saved in the drawing file and is lost on exit. A MOP whose entity was deleted in Design and the gcode simulator (a later Sim tab) are not covered.
- Under Xvfb without a window manager dialogs need `xdotool windowfocus` to receive keys.

## References

- `src/CamAll.App/MainWindow.Shell.cs`, `MainWindow.Panels.cs`, `MainWindow.Overlays.cs`, `MainWindow.Toolbox.cs`, `MainWindow.Tabs.cs`, `MainWindow.Output.cs`, `MainWindow.Messages.cs`, `MainWindow.Commands.cs`, `Dialogs.cs`, `PropertyGrid.cs`, `Theme.cs`, `Icons.cs`, `Styles.axaml`
- `src/CamAll.Core/Session/Palette.cs`, `CommandSearch.cs`, `PropertyRows.cs`, `Options.cs`, `ToolboxLayout.cs`, `Model/UndoStack.cs`
- Design: [ui-workspace.md](../design/ui-workspace.md), [ui-theme.md](../design/ui-theme.md), [config-system.md](../design/config-system.md)
- Decision: [workspace modes](../decisions/2026-10-08-2330-ui-workspace-modes-cad-lock-undo-scope-regenerate-on-entry-output-panel.md)
- Decision: [themes and workspaces](../decisions/2026-10-08-1800-ui-shell-theme-tokens-workspaces-command-table-palette-search.md)
