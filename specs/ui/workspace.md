# Workspace

WHAT: Surviving shell behaviour inside fixed stages: header and menus, command table and search, Project tree, Libraries window, Inspector, status bar, Messages/notifications, keyboard shortcuts, localisation, help/update stub.
HOW: Code-built Avalonia UI (no MVVM) in `MainWindow.Shell.cs`/`MainWindow.Panels.cs`/`MainWindow.Messages.cs`/`MainWindow.Overlays.cs` over Core session services (`CommandSearch`, `ShortcutFile`, `Translations`, `PropertyRows`, `LibraryRows`, `DrawingTree` in App). Layout frame (stages, panels, stage bar) defined in [stages.md](stages.md); this document covers content/behaviour of those regions only.

## Scope

- In scope: header (app menu, undo/redo/save/document name, search field, panel toggles, settings incl. Theme menu), one command table with ids/titles/icons/shortcuts, Ctrl+K command search, Project tree content and eye toggles, Libraries window, Inspector (PropertyGrid/MopInspector), status bar segments, Messages panel and toasts, keyboard shortcut loading/remapping file, localisation loading/fallback, help/update-check entry points.
- Out of scope: stage navigation/toolbox/preview behaviour ([stages.md](stages.md)), theme tokens/styling ([theme.md](theme.md)), viewport interaction ([viewport.md](viewport.md)), options/settings/system-folder configuration mechanics ([../config/config.md](../config/config.md) — cross-linked, not duplicated here), document model semantics ([../document/document.md](../document/document.md)).

## Constraints

- Superseded old workspace layout deleted entirely: tab strip, Active Tool bar, activity rail, workspace bar, floating/left toolbox, Output panel with Simulation tab. Do not reintroduce as alternate layouts.
- Code-built UI, no MVVM; native window decorations kept (no custom title bar); header row lives inside window below native decorations.
- One command table (`Def(id, title, shortcut, action, …)`) drives menus, stage bar, search and shortcuts; duplicate shortcut registration fails startup.

## Requirements

### [X] Header: app menu, undo/redo/save, document name, search, panel toggles, settings

Single header row (inside native decorations): application menu (File/Edit/View/… command groups), Undo/Redo, Save, current document name, command-search activation, Project/Properties panel toggles, Settings menu containing Theme submenu (Dark/Warm/Cool, check = `Options.Theme`).
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`Def`)
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`RefreshBar`)
Rationale: Shell-theme decision — code-built shell, native decorations kept, theme switch in settings menu/header area; stages decision keeps header across stages.

### [X] One command table drives menus, stage bar, search, shortcuts

`Def(id,title,shortcut,action,enabled,checked)` registers every command once with icon (by id), workspace/stage affinity where relevant, and shortcut. Menus, stage-bar buttons, toolbox lists and command search all resolve ids through this table; unknown icon id throws in `Icons.For`.
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`Def`)
Sources: `src/CutSense.App/Icons.cs` (`Icons`)
Rationale: Shell-theme decision — single command table with icon+workspace per command; duplicate shortcuts impossible by construction/fail-fast.

### [X] Command search Ctrl+K with ranked results and recents

Ctrl+K (and header search field) opens centred overlay card (520px, radius 8): type-to-filter over title/path with ranking (title prefix > word prefix > title contains > path contains via `CommandSearch.Rank`), arrow-key navigation, Enter runs, Esc closes. Empty query shows up to 5 recent commands (`RecentCount`), recents updated on run, session-persisted list in header state.
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`BuildSearchLayer`)
Sources: `src/CutSense.Core/Session/CommandSearch.cs` (`CommandSearch`)
Sources: `src/CutSense.Core/Session/CommandSearch.cs` (`Rank`)

### [ ] Command search synonyms/aliases

Description: Search matches synonym/alias terms (e.g. "zoom fit" for Fit View) beyond title/path text.
Acceptance: Alias query returns intended command at rank <= word-prefix results.

### [X] Project tree (DrawingTree): layers, entities, Groups, eye visibility

Tree shows Layers > Entities with visibility dimming, Groups folder node listing document groups with member counts and their entities. Eye button per layer/entity/group toggles visibility (`Workspace.ToggleVisible`); hidden items dimmed (opacity 0.45). Selecting tree node selects corresponding objects in view.
Sources: `src/CutSense.App/DrawingTree.cs` (`DrawingTree`)
Sources: `src/CutSense.App/DrawingTree.cs` (`GroupsFolder`)

### [ ] Project tree reorder and F2 rename

Description: Drag/keyboard reorder of layers/entities and F2 rename of nodes in Project tree. Not found in `DrawingTree.cs` verification.
Acceptance: Reorder persists in document order; F2 edits label and updates document name.

### [X] Libraries window (non-modal, system tree + grid)

Separate non-modal `LibrariesWindow`: system tree left (Configuration, Presets, Tool Libraries, …), property grid right. Edits applied directly (system-wide, not undoable) and mark library modified; preset/tool rename and tool name-format pattern supported via `LibraryRows`.
Sources: `src/CutSense.App/LibrariesWindow.cs` (`LibrariesWindow`)
Sources: `src/CutSense.Core/Session/LibraryRows.cs` (`OwnerOf`)

### [ ] Libraries: Materials and MachineDefs content, tree icons

Description: Materials and Machine Definitions sections populated with editable content (currently reserved/empty); tree nodes carry icons like rest of shell.
Acceptance: Both sections list real entries, editable via grid; nodes show icons.

### [X] Inspector: PropertyGrid and MopInspector

Properties panel shows `PropertyGrid` (compact label/value rows from `PropertyRows` for selected node, or common rows for multi-selection of same type) and `MopInspector` for MOPs. Locked-layer row explains pick exclusion. MOP Geometry row triggers source picking (see [stages.md](stages.md)).
Sources: `src/CutSense.App/PropertyGrid.cs` (`PropertyGrid`)
Sources: `src/CutSense.App/MopInspector.cs` (`MopInspector`)
Sources: `src/CutSense.App/MainWindow.Panels.cs` (`ShowInInspector`)

### [X] Status bar

Bottom status bar (`BuildStatusBar`) shows selection/context info, document/stage state, generation/preview staleness notices and unread message badge. Clicking issues area opens Messages panel.
Sources: `src/CutSense.App/MainWindow.Panels.cs` (`BuildStatusBar`)
Sources: `src/CutSense.App/MainWindow.Messages.cs` (`ShowToast`)

### [X] Messages panel, severity filter, Copy/Clear, toasts, unread badge

Messages tab lists timestamped messages (HH:mm:ss, severity token colour/icon) filterable by per-severity toggles; Copy copies shown messages as text; Clear clears. Warning/error messages raise toasts (max 4, warning auto-dismiss ~6s, error until closed) when panel closed, tooltip "Open in Messages"; clicking toast opens Messages, selects message, resets filter if needed. Unread errors/warnings while panel closed feed status-bar badge.
Sources: `src/CutSense.App/MainWindow.Messages.cs` (`BuildMessagesPanel`)
Sources: `src/CutSense.App/MainWindow.Messages.cs` (`ShowToast`)
Sources: `src/CutSense.App/MainWindow.Messages.cs` (`CopyMessages`)
Sources: `src/CutSense.App/MainWindow.Messages.cs` (`ClearMessages`)

### [ ] Message click selects object in view

Description: Clicking a message referencing an object selects/highlight that object in view (beyond opening Messages panel and selecting the message row).
Acceptance: Object-referencing message click selects entity in view and flashes/highlights it.

### [X] Keyboard shortcuts from shortcuts.json, remappable by file

Shortcuts loaded at startup from `shortcuts.json` in system folder via `ShortcutFile.Load`; "Save Shortcuts File" writes current bindings via `ShortcutFile.Save` (applied next start). Duplicate/conflicting bindings rejected at load/registration.
Sources: `src/CutSense.Core/Session/ShortcutFile.cs` (`ShortcutFile`)
Sources: `src/CutSense.Core/Session/ShortcutFile.cs` (`Load`)
Sources: `src/CutSense.Core/Session/ShortcutFile.cs` (`Save`)

### [ ] In-app shortcut editor, Ctrl+Tab stage cycling, F1 help

Description: Graphical shortcut editor; Ctrl+Tab cycles stages/documents; F1 opens help. None delivered (file remapping only).
Acceptance: Editor lists commands with capture-rebind; Ctrl+Tab switches stage; F1 opens help topic.

### [X] Localisation: JSON translations, English fallback, restart to apply

`Translations.Load(systemFolder, language)` reads `translations/<Language>.json` once at start; `Translations.T(english)` returns translation or English fallback for missing file/key. Changed Language option applies after restart. Missing/unreadable file reported once, UI continues in English.
Sources: `src/CutSense.Core/Session/Translations.cs` (`Translations`)
Sources: `src/CutSense.Core/Session/Translations.cs` (`T`)
Sources: `src/CutSense.Core/Session/Translations.cs` (`Load`)

### [ ] Download Translations / in-app language switch without restart

Description: Download additional translation files and switch language live. Not delivered.
Acceptance: Language picker downloads/selects file; UI re-renders in chosen language without restart.

### [ ] Help content and update check

Description: In-app help topics and periodic/manual update check with user-visible result. Entry points only in legacy spec; no implementation verified.
Acceptance: Help menu opens relevant topic; update check reports up-to-date or available version, dismissible.

### [X] Sticky drawing/editing tools; no Repeat Commands

Running a drawing tool keeps it active after Finish for next shape (sticky), Select always available; former Repeat Commands feature removed. Tool state lives in `ViewportControl` tool handling.
Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`)
Rationale: Workspace modes decision — sticky tools + fixed Select survive; Repeat Commands deleted.

### [X] Dialogs via common frame used by shell actions

Shell confirmations, prompts and file dialogs go through `Dialogs.Frame/Choose/Info/Ask/OpenFile/SaveFile` (Enter=primary, Esc=close) rather than ad-hoc windows.
Sources: `src/CutSense.App/Dialogs.cs` (`Dialogs`)
Rationale: Shell-theme decision — one dialog frame for consistent keyboard behaviour across shell.
