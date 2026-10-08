# Decision Summary: entity groups and entity visibility

Date: 2026-10-08

## Context

Users need to select, hide and machine sets of shapes as one unit (grouping by sets), and to hide single entities without touching layers. Hiding must not silently change gcode.

## Changes Made

- `Entity.Visible` flag and `Entity.GroupId`; `Drawing.Groups` list; `GroupCommands`; MOP `GroupIds` resolved in `SourceShapes`; Browser Groups node and eyes. See [document-session.md](../implemented/document-session.md#groups-and-entity-visibility).

## Decisions And Rationale

- Membership lives on the entity (one group per entity, one level): no member lists to keep in sync, undo and replacement keep working; nesting was out of scope for simplicity.
- Visibility is display-only: toolpaths and gcode are unchanged by a view choice.
- MOPs reference group ids and resolve members at generation, so adding a shape to a group updates the toolpath without editing the MOP.
- Group = Ctrl+Shift+G, Ungroup = Ctrl+Alt+G because Ctrl+G is already Snap to Grid; Space toggles visibility only with the view focused, like other plain keys.
