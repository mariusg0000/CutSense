# Decision Summary: Workspace modes (CAD lock, undo scope, regeneration on entry, Output panel)

Date: 2026-10-08

## Context

The Design, Machining and Output tabs only switched command sets, so CAD edits in Machining could invalidate the geometry that MOPs and toolpaths reference, toolpaths were regenerated while the user was still drawing, and gcode produced earlier could be sent to the machine after the drawing had changed.

## Changes Made

- Each tab has its own toolbox; its picker lists only that tab's commands plus the neutral ones. The tabs and an Active Tool button moved from the header into a strip above the left area.
- Machining locks every CAD modification; selection, zoom, pan and MOP/Part/tab edits stay allowed.
- Undo and Redo in Machining apply only to steps recorded in Machining (scope on `UndoStack`).
- Toolpaths regenerate on entering Machining or Output when the document changed; not while in Design.
- Output shows the last produced gcode with an up-to-date or out-of-date status.

Details: [ui-shell.md](../implemented/ui-shell.md), [ui-workspace.md](../design/ui-workspace.md).

## Decisions And Rationale

- One toolbox per tab: the tab matches the task, so the tools shown fit it; the Active Tool menu runs a rarely used command once without changing the toolbox.
- Lock instead of warning: a blocked path would leave stale MOP references; locking all paths keeps the geometry stable while machining.
- Undo scope instead of separate undo stacks: one stack keeps history simple; refusing steps from another mode is enough to keep the lock intact. Separate stacks were left out of scope.
- Regeneration on entry instead of live in Design: Design edits stay fast and Machining is always current; Design may show stale toolpaths, accepted without a marker.
- The gcode text and its document revision are kept in memory only; the out-of-date status compares revisions. Saving it in the drawing file was left out of scope.
- A MOP whose entity was deleted in Design is not handled yet (deferred).
- Drawing tools are sticky and the Select tool is the fixed first toolbox button: a tool chosen from the toolbox otherwise fell back to selection after one use, which forced a re-pick for every object. The Repeat Commands option was removed because it only duplicated this behaviour. Edit commands stay one-shot because they capture the selection when they start.
