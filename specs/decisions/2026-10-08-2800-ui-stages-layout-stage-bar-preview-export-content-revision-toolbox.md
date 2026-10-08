# Decision Summary: UI stages layout

Date: 2026-10-08

## Context

The first shell spread navigation over a tab strip, Active Tool, activity rail, workspace bar and floating toolbox; Simulate and Output produced separate gcode; the tree eye excluded operations from machining; display toggles marked gcode out of date. See [ui-stages.md](../design/ui-stages.md).

## Changes Made

- Three fixed stages in the header; one stage bar with group menus and the customizable toolbox (existing `Options.Toolboxes`, one list per stage).
- Project and Properties panels plus a bottom Messages | Agent panel.
- Preview & Export holds one in-memory gcode result (`GcodePreview`) shared by toolpath view, simulation, G-code view and export.
- `Workspace.ContentRevision` split from `Revision`; eye = visibility, checkbox = Include in machining.
- CAD lock extends to Preview & Export; undo scope is the current stage id.

Delivered behavior: [ui-shell.md](../implemented/ui-shell.md), [cam-simulator.md](../implemented/cam-simulator.md).

## Decisions And Rationale

- Toolbox stays customizable (user decision), moved into the stage bar: one surface replaces eight overlapping ones while keeping per-stage user control.
- One shared preview: the exported file is exactly what was simulated and inspected; Export is disabled while out of date, so stale gcode cannot be sent to the machine.
- Staleness compares `ContentRevision`: display toggles and toolpath generation no longer invalidate gcode.
- Third stage keeps id `ws.output`, so saved settings and shortcuts stay valid.
- Supersedes the Output panel, Active Tool and tab strip parts of the [workspace modes decision](2026-10-08-2330-ui-workspace-modes-cad-lock-undo-scope-regenerate-on-entry-output-panel.md); CAD lock, undo scope and regenerate-on-entry are kept.
