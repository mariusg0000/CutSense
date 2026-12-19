# Stages

WHAT: Fixed three-stage application layout (Design, Machining, Preview & Export) with per-stage customizable toolbox, Project/Properties panels, Messages/Agent bottom panel, CAD lock and undo scope per stage, regeneration on stage entry, and one shared in-memory G-code preview/export.
HOW: Avalonia `MainWindow` partials (`MainWindow.StageBar.cs`, `MainWindow.Shell.cs`, `MainWindow.Preview.cs`, `MainWindow.Panels.cs`, `MainWindow.Overlays.cs`) over Core session state (`Workspace`, `Options.Toolboxes`, `ToolboxLayout`, `GcodePreview`). Stage ids are `ws.design`, `ws.machining`, `ws.output`.

## Scope

- In scope: stage navigation, stage bar and toolboxes, active-tool HUD, Project/Properties/Messages/Agent panels within stages, stage modes (CAD lock, undo scope, regeneration on entry), Preview & Export content, honest (non-content) display controls.
- Out of scope: drawing view rendering and picking ([viewport.md](viewport.md)), theme tokens and control styling ([theme.md](theme.md)), shell chrome, command search, Inspector details, status bar, shortcuts, localisation ([workspace.md](workspace.md)), options/settings persistence details ([../config/config.md](../config/config.md)), G-code generation itself ([../gcode/output.md](../gcode/output.md)), simulation rendering ([../cam/simulator.md](../cam/simulator.md)).

## Constraints

- Stage ids: `ws.design`, `ws.machining`, `ws.output`; third stage titled "Preview & Export". Id `ws.output` kept for compatibility although superseded Output panel layout deleted.
- No Active Tool bar, no workspace tab strip, no activity rail, no workspace bar, no floating toolbox: these superseded layouts are deleted, not migrated. Toolbox customization lives in the stage bar.
- G-code preview is session-memory only, bound to `ContentRevision`; not persisted to document.

## Requirements

### [X] Fixed stage navigation in header

Segmented stage control in header: Design, Machining, Preview & Export. Selecting a stage switches stage bar, toolbox, panels focus and view lock state via `SetWorkspace`. Shortcuts Ctrl+D1, Ctrl+D2, Ctrl+D3.
Sources: `src/CutSense.App/MainWindow.StageBar.cs` (`BuildStageBar`)
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`SetWorkspace`)
Rationale: Stages layout decision — fixed stages replace free workspaces/tab strip; only Design/Machining/Preview & Export exist.

### [X] Stage bar with per-stage customizable toolbox

Each stage has its own toolbox button list stored in `Options.Toolboxes[stage id]`. User can add commands via command-search picker, remove a button, move it left/right, or reset the stage toolbar. Edits saved through `ToolboxLayout` and persisted on exit. Buttons naming unknown commands are skipped.
Sources: `src/CutSense.App/MainWindow.StageBar.cs` (`BuildStageBar`)
Sources: `src/CutSense.Core/Session/ToolboxLayout.cs` (`ToolboxLayout`)
Sources: `src/CutSense.Core/Session/Options.cs` (`Toolboxes`)
Rationale: Stages layout decision — toolbox customization moved from deleted workspace bar into stage bar, one list per stage id.

### [X] Fixed Select tool present in every stage toolbox

Select (pointer) tool is fixed at start of each stage toolbox and cannot be removed; other tools are customizable per stage.
Sources: `src/CutSense.Core/Session/ToolboxLayout.cs` (`NewToolboxes`)
Rationale: Workspace modes decision (surviving part) — Select always available; Repeat Commands removed, sticky tools otherwise.

### [ ] Toolbox overflow into menu when stage bar too narrow

Description: When stage bar width insufficient, overflow tools move to overflow menu instead of clipping.
Acceptance: Resize window narrow; all stage tools reachable via overflow; order preserved on widen.

### [X] Active tool shown in HUD overlay

While a drawing/editing tool runs, HUD at bottom centre of view shows tool icon and name, prompt text, coordinate input, tool actions (e.g. Polyline Close), Finish and Cancel. HUD buttons not focusable; view keeps keyboard focus unless coordinate field focused by typing. Two-row layout keeps HUD inside narrow views.
Sources: `src/CutSense.App/MainWindow.Overlays.cs` (`BuildHud`)
Sources: `src/CutSense.App/MainWindow.Overlays.cs` (`RefreshHud`)
Rationale: Stages layout decision — active tool feedback in view HUD, not a separate Active Tool bar (deleted).

### [X] Project and Properties panels, Messages/Agent bottom panel

Project panel left (drawing tree), Properties panel right (Inspector), bottom panel with Messages and Agent tabs. Panel visibility toggles in header; sizes and shown states persisted (`ProjectPanelWidth`, `PropertiesPanelWidth`, `MessagesHeight`, bottom tab/open state). Narrow window: Project panel collapses first, then Properties.
Sources: `src/CutSense.App/MainWindow.Panels.cs` (`ToggleBottom`)
Sources: `src/CutSense.App/MainWindow.Panels.cs` (`BuildStatusBar`)
Rationale: Stages layout decision — Project/Properties/Messages layout survives inside fixed stages; separate workspace layout deleted.

### [X] MOP Geometry picking from Properties

MOP Inspector Geometry row offers pick mode: clicking entities in view toggles them in picked set, highlighted in view; Finish stores sources as one undo step via `Workspace.SetMopSources`, Esc keeps previous sources.
Sources: `src/CutSense.Core/Session/EditTools.cs` (`PickSourcesTool`)
Sources: `src/CutSense.Core/Session/Workspace.cs` (`SetMopSources`)

### [X] Preview & Export: one in-memory G-code, three views

Preview stage shows one in-memory G-code produced from current document, in views Toolpaths, Simulation, G-code. Switching views does not regenerate. Export writes bytes equal to current preview G-code.
Sources: `src/CutSense.Core/Session/GcodePreview.cs` (`GcodePreview`)
Sources: `src/CutSense.Core/Session/GcodePreview.cs` (`Produce`)
Sources: `src/CutSense.App/MainWindow.Preview.cs` (`PreviewCurrent`)
Rationale: Stages layout decision — one shared preview, byte-equal export; superseded Output panel/Simulation tab layout deleted.

### [X] Stale preview disables Export

Preview carries `ContentRevision` at production time; `IsCurrent` false after document content change. Export disabled while stale; re-entering Preview stage (or updating) regenerates.
Sources: `src/CutSense.Core/Session/GcodePreview.cs` (`IsCurrent`)
Sources: `src/CutSense.App/MainWindow.Preview.cs` (`EnterPreviewStage`)
Rationale: Stages layout decision — staleness judged by content revision, not per-view state.

### [X] Honest controls: display state does not change content

Display toggles (grid, axis, toolpath visibility, eye/visibility in tree, layer visibility) and toolpath generation do not bump `ContentRevision`; only content edits do. Eye toggles visibility only; Include-in-machining checkbox is separate concept in document/Machining specs.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`ContentRevision`)

### [X] CAD lock outside Design stage

In Machining and Preview stages geometry editing locked: any running drawing tool ended on stage entry, view locked for CAD edits. Blocked editing attempts do not modify document.
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`SetWorkspace`)
Rationale: Workspace modes decision — CAD lock replaces warning-only approach; kept unchanged by stages decision.

### [X] Undo scope limited to current stage

Undo stack scope set to current stage id on stage entry (`Undo.Scope = stage id`); undo/redo cannot cross stage boundary.
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`SetWorkspace`)
Sources: `src/CutSense.Core/Session/Workspace.cs` (`Undo`)
Rationale: Workspace modes decision — single undo stack scoped per stage; kept by stages decision.

### [X] Toolpath regeneration on stage entry

No regeneration in Design. On entering Machining or Preview, if `ContentRevision` changed since last generation and MOPs exist, toolpaths regenerated once (`RegenerateNow`). In Machining, debounced auto-regeneration (`AutoRegenerateToolpaths`) may also run after edits.
Sources: `src/CutSense.App/MainWindow.Shell.cs` (`SetWorkspace`)
Sources: `src/CutSense.App/MainWindow.Preview.cs` (`RegenerateNow`)
Sources: `src/CutSense.Core/Session/Options.cs` (`AutoRegenerateToolpaths`)
Rationale: Workspace modes decision — regenerate on entry by content revision; stages decision keeps it.

### [ ] Export scope selector in Preview & Export

Description: Choose export scope (whole drawing / part / single MOP) before Export.
Acceptance: Scope selector visible in Preview stage; Export produces G-code for selected scope only.

### [ ] Empty-document guidance

Description: Empty document (no geometry) shows guidance toward first drawing tool instead of blank view/toolboxes.
Acceptance: New empty document displays guidance text/action in view or Project panel; guidance disappears after first entity created.

### [ ] Pin command to stage toolbar from search/menus

Description: "Pin to toolbar" action adds command to current stage toolbox from command search or menu.
Acceptance: Pin action available; pinned command appears in current stage toolbox and persists.

### [P] Multi-DPI / multi-monitor stage layout matrix

Description: Deferred. Layout and HUD/panel behaviour verified across DPI scaling factors and mixed-DPI monitors.
Acceptance: Tested at 100%/125%/150% scaling; no clipped HUD, stage bar wraps or overflows accessibly.
Reason: Postponed — no multi-DPI test environment in current verification pass.

### [ ] Window (rectangle) selection while MOP source picking

Description: During `PickSourcesTool`, rectangle/window selection adds enclosed entities to picked set.
Acceptance: Drag rectangle in pick mode toggles enclosed entities; Finish stores full set as one undo step.

### [ ] MOP source entity deleted in Design handled explicitly

Description: If entity picked as MOP source is deleted in Design, Machining shows defined behaviour (warning and/or repair) instead of silent stale reference.
Acceptance: Delete picked source entity, enter Machining: MOP reports missing source; no crash, G-code generation excludes or flags it per stated rule.
