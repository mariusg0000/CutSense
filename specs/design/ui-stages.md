# UI stages layout

WHAT: Redesign of the main window around three fixed stages (Design, Machining, Preview & Export): header navigation, one stage bar with a customizable toolbox, Project and Properties panels, one preview result shared by toolpath view, simulation and gcode export.
HOW: Replaces the tab strip, Active Tool, activity rail, workspace bar and floating toolbox of [ui-workspace.md](ui-workspace.md) (requirements Main window layout, Workspaces, Configurable toolbox, Tab strip and Active Tool, Workspace modes are superseded where they conflict). Command table, Ctrl+K search, themes, dialogs, HUD and toasts stay.

Implemented: [ui-shell.md](../implemented/ui-shell.md), [cam-simulator.md](../implemented/cam-simulator.md); decision: [stages layout](../decisions/2026-10-08-2800-ui-stages-layout-stage-bar-preview-export-content-revision-toolbox.md).

## Scope

Window layout, command surfaces, panels, preview and export flow, and the behavior fixes that the layout depends on (revision split, visibility versus machining inclusion). No new CAM algorithms, no free docking, no new machining-setup data model.

Approval (document scope): approved 2026-10-08 (user "go" on plan `plan.md` T1 to T6). Defaults applied for the open points: toolbox horizontal in the stage bar; CAD lock extends to Preview & Export; Export disabled while the preview is out of date.

Rationale: navigation moved with the side panel, eight command surfaces overlapped, Active Tool mixed two jobs, Sim and Output produced separate gcode, the eye icon excluded operations from machining, and display toggles marked gcode out of date.

## Requirements

### [X] Fixed stage navigation

**Description:** Design, Machining, Preview & Export as a segmented control centred in the header; never moves, same form with any panel state. Ctrl+1..3. Stage id of the third remains `ws.output`.

**Acceptance:** the control is in the header in every panel state and window size.

### [X] Stage bar and customizable toolbox

**Description:** One bar under the header: fixed Select, the stage's group menus (Design: Draw, Modify, Transform, Combine, Surface, Inspect, Import; Machining: Setup, Operation, Holding Tabs; Preview & Export: view switch, post processor, status chip, Update, Export), the pinned toolbox with "+" picker and right-click Remove / Move / Reset (existing `Options.Toolboxes` model, one list per stage, saved with the options), primary actions on the right. Hidden pinned buttons go to an overflow button. No Active Tool button, no workspace bar, no rail.

**Acceptance:** every command remains reachable (stage menu, application menu, context menu or Ctrl+K); add, remove, move and reset per stage survive a restart.

### [X] Active tool in the HUD

**Description:** While a tool runs, the HUD shows its icon, name, prompt, coordinate field, tool actions (Polyline: Close), Finish and Cancel; its stage-bar button is checked. With no tool nothing claims to be active.

**Acceptance:** no persistent "active tool" indicator outside a running tool.

### [X] Project and Properties panels

**Description:** Project (layers, Machining, Parts, MOPs) left, Properties right, Messages and Agent in a collapsible bottom panel opened from status-bar badges; widths, heights and open states persisted; narrow windows collapse Project first, then Properties, keeping the view at least 480 px. The tree expands the stage's section. Properties without a selection shows the Drawing (Design) or the Machining node. Properties drop the filter, A-Z and Help area (descriptions as tooltips); Libraries open in a separate window. A Geometry section in the MOP properties shows the source count, highlights the sources in the view and edits them with a pick tool.

**Acceptance:** at 1280 x 820 and 1024 x 700 no control is clipped; panel state survives a restart; a MOP's sources can be changed without typing ids, in one undo step.

### [X] Preview & Export

**Description:** One in-memory gcode result feeds the views Toolpaths, Simulation and G-code; the simulator and the export use that text, not a second produce. Out-of-date status follows the content revision; Update re-produces; Export writes exactly the previewed text and is disabled while out of date. Preview replaces the Output panel and the Sim tab.

**Acceptance:** the exported file is byte-equal to the G-code view; after a MOP change the status is out of date and Export is disabled until Update.

### [X] Honest controls

**Description:** Display toggles and toolpath generation do not change the content revision (gcode stays current); the eye means visibility (layers, groups, entities), a checkbox means Include in machining (Parts, MOPs).

**Acceptance:** toggling Show Toolpaths never marks gcode out of date; toggling visibility never changes machining inclusion and the reverse.

### [X] Stage modes

**Description:** CAD is locked in Machining and Preview & Export (selection, zoom, pan, MOP, Part and holding-tab edits allowed); Undo and Redo apply only to steps recorded in the current stage; blocked message "Geometry locked · edit it in Design". Regeneration on entry as before, compared on the content revision.

**Acceptance:** no geometry change by any path in a locked stage; undo never reverts a step of another stage.

## Open Questions

- Deferred: export scope selector, empty-document guidance, message click selects object, multi-DPI matrix, "Pin to toolbar" from menus.
