# Plan: Entity visibility and groups

Objective: (1) every CAD element can be hidden and shown (eye toggle in the Browser, Space, Inspector), not only layers; (2) entities can be grouped; a group is selected, hidden, shown and used as a machining source as one unit, so a MOP (toolpath) can reference a group instead of single objects.

Status: APPROVED 2026-10-08 (user "go"; the user left and asked for the best decisions without interruption). One git commit after each task. Previous plan (workspace modes) is complete and in git history.

## Working rules

- One commit per task; messages end with the attribution lines of the session (`Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`, `Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy`).
- Order per task: Implement, Test (from the acceptance criteria), then Specify at the end (T6). Design is recorded in T0.
- Tests: `export PATH=$HOME/.dotnet:$PATH`; `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1`, then grep `" error |Passed!|Failed|\[FAIL\]"`. `Scenario9` is flaky (gcode header timestamp); re-run once. GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh` (rail icons at x=32: y78 Design, y112 Machining, y146 Output; popups work; dialogs need `xdotool windowfocus`). Close the app with Ctrl+Q.
- KISS; English code, docs, commits; `WHAT:`/`HOW:` headers on new files; no migration code (development status; old files simply lack the new fields and read as defaults).
- Never `pkill -f CamAll.App`. Never commit `malz_cad6.pdf` or `need_compaction.md`: stage with `git add -A ':!need_compaction.md' ':!malz_cad6.pdf'`.
- Task boundary compaction between tasks: close the task (tests, specs when due, plan.md, active_task.md, commit), write `need_compaction.md`, end the turn with only "need compaction". After "Continue": delete `need_compaction.md`, read `active_task.md`, do the next task.
- Chat with the user in Romanian, telegraphic.

## Decisions (taken autonomously, user away)

1. **Entity visibility:** `Entity.Visible` (default true), saved as `"visible": false` only when false. An entity is shown/selectable/printed/exported only if its layer AND itself are visible. Hiding is display-only: MOPs on hidden entities still generate toolpaths (hiding must not silently change the gcode). Hidden entities are excluded from Zoom Fit extents, select all, picking, snapping, print, DXF and STL export (same as hidden layers).
2. **Where to toggle:** eye on every entity node, group node, layer, Part and MOP in the Browser; Space (Hide/Show Selected) on any selected node, including entities selected in the view; context menu Hide/Show; Inspector row "Visible" for entities. Allowed in Machining too (display only, not a CAD modification; the undo scope rule still applies: it is recorded in the current workspace).
3. **Group model:** a group is `EntityGroup { Id, Name }` in `Drawing.Groups`; membership is `Entity.GroupId` (0 = none). One level, no nesting (KISS); an entity is in at most one group; a group may span layers; a group with no members disappears (pruned when the last member leaves or is deleted). Group ids come from a counter saved in the file (`lastGroupId`), never reused.
4. **Group editing commands (Design only, CAD edits, blocked in Machining):** `edit.group` (Ctrl+G) groups the selected entities (entities already in a group are moved to the new group); `edit.ungroup` (Ctrl+Shift+G) dissolves the groups of the selection. Both are undoable. Clone/copy/paste/array results are not grouped (GroupId reset) so copies never silently join the source group.
5. **Selection:** clicking or rectangle-selecting any member of a group in the view selects the whole group; the Browser can select a single member (entity node) to edit it alone (Move then moves only that entity: it is explicitly not the whole group). Selecting a group node in the Browser selects all members. Delete of a selected group = delete of all its members.
6. **Group in the Browser:** a top-level node "Groups" under the drawing lists the groups; each group node has the eye, type icon, member count, rename (F2) and its member entities as children. Entity nodes under layers stay. Group visibility: eye on = all members visible; toggling sets all members. A group with mixed members shows as visible.
7. **Machining on groups:** `Mop.GroupIds` (saved as `groupIds`) next to `PrimitiveIds`. A MOP source = entities of PrimitiveIds + current members of GroupIds (resolved at generation by `Mop.SourceIds(drawing)`, de-duplicated, group members in drawing order). Adding a MOP from a selection that contains whole groups references those groups (GroupIds) and the remaining entities individually. Group membership changes therefore flow into the toolpath on the next generation. A group id that no longer exists gives the same warning as a missing entity. The Inspector shows "Group IDs" next to "Primitive IDs" (advanced).
8. **Deleted-entity MOP handling stays deferred** (existing behaviour: warning "Source object N no longer exists").
9. **Machining workspace:** group/ungroup are CAD edits and blocked; selecting groups/members works; adding a MOP on a selected group works.
10. **Out of scope:** nested groups, group transforms as a unit beyond selecting all members (Move/Rotate act on the selected members, which is the whole group when selected in the view), group colour/style, hiding by tag, drag and drop in the Browser.

## Tasks

| Task | Content | Status |
|---|---|---|
| T0 | Design: record the requirements in `specs/design/` | done |
| T1 | Core: `Entity.Visible`, effective visibility everywhere, persistence, toggle with undo, Inspector row, tests | done |
| T2 | Core: groups model, persistence, group/ungroup/delete/copy rules with undo, selection expansion, tests | done |
| T3 | Core: MOP sources by group (`GroupIds`, `SourceIds`, generators, persistence, AddMop, Inspector), tests | done |
| T4 | App: Browser (eye on entities, Groups node, menus, selection sync), commands Group/Ungroup/Hide/Show, view selection of groups | done |
| T5 | App: GUI verification and fixes (Design and Machining), toolbox/command search entries, icons | done (no changes needed) |
| T6 | Specify: implemented docs, design marks `[X]`, index, decision record; full tests; `Status: completed` | pending |

### T0 Design
- Load the `specs` skill. In `specs/design/document-model.md` add the requirements `Entity visibility` and `Groups` (progress `[ ]`, approval 2026-10-08 by "go"), with the rationale: hiding lets the user work on part of a busy drawing without deleting; hiding does not change gcode; groups let one toolpath cover a set of shapes that belong together and keep that set when shapes are added; a group is one unit for select/hide/machining.
- In `specs/design/ui-workspace.md`: Browser requirement mentions the eye on entities and groups (progress stays `[X]` for the delivered part; add the pending part as a new line marked pending in the description), the context menu commands, Space. In `specs/design/cam-operations-common.md`: MOP sources can be groups. `specs/design/cad-entities.md`: Common entity properties gets `Visible` and `Group`.
- Acceptance (design): hiding an entity removes it from view, picking, print and export but not from toolpath generation; the eye works on layer, group, entity; Ctrl+G groups, Ctrl+Shift+G ungroups, both undoable; clicking a member selects the group; a MOP on a group machines all members and follows membership changes; saved files keep groups, visibility and MOP group sources.
- Commit: design only (plus plan.md, active_task.md).

### T1 Core: entity visibility
- `Model/Entities.cs`: `public bool Visible { get; set; } = true;` on `Entity` (common property).
- `Model/Drawing.cs`: `IEnumerable<Entity> VisibleEntities => Layers.Where(l => l.Visible).SelectMany(l => l.Entities).Where(e => e.Visible)`; `VisibleExtents` uses it.
- Replace the layer-visible enumerations with `VisibleEntities`: `Session/Picking.cs` (3 sites, keep the locked check for layers), `Session/Workspace.cs` SelectAll (line ~520, keep locked), `App/ViewportControl.cs` (draw loop ~166, bitmaps ~414, ~472 per-layer loop: skip hidden entities), `Io/PrintPdf.cs`, `Io/DxfWriter.cs` (entities within visible layers), STL export (`SurfaceCommands.Visible`).
- `Io/DrawingFile.cs`: write `visible: false` only when hidden; read it.
- `Session/Workspace.cs` `ToggleEnabled`: accept `Entity` (Get/Apply); keep "all take the opposite of the first one's state".
- `Session/PropertyRows.cs`: entity rows get "Visible" (General, flag) with undo like the layer row.
- Tests (new `tests/CamAll.Tests/EntityVisibilityTests.cs`): hidden entity is not picked, not in VisibleEntities, not in extents, not in DXF export; stays in generated toolpaths (MOP on a hidden rectangle still generates); save/load round trip keeps it hidden; ToggleEnabled with undo/redo; default file without the field loads visible.
- Verify: full tests; commit "Core: per-entity visibility (T1)".

### T2 Core: groups model
- New `Model/EntityGroup.cs` (`WHAT:`/`HOW:` header): `EntityGroup { int Id; string Name }`. `Entity.GroupId` (int, 0 = none). `Drawing.Groups` (List), `Drawing.LastGroupId` (saved), `Drawing.FindGroup(id)`, `Drawing.GroupMembers(group)` (drawing order), `Drawing.GroupOf(entity)`, `Drawing.PruneGroups()` (removes groups without members).
- `Io/DrawingFile.cs`: save `groups` (`[{id, name}]`), `lastGroupId`, entity `group` (only when non-zero); load them; unknown/missing group id on an entity reads as ungrouped.
- `Session/EditCommands.cs` or a new `Session/GroupCommands.cs`: `Group(ws, entities)` (new group named "Group N", min 2 entities, snapshot old GroupIds, `ws.Do` with undo), `Ungroup(ws, entities)` (clears GroupId of every member of the groups touched), `ExpandGroups(drawing, entities)` (adds all members of the groups of the given entities, no duplicates, drawing order).
- Delete (`Workspace.DeleteEntities`) prunes groups (undo restores because GroupId stays on the entity; prune only affects the Groups list: do the prune lazily, i.e. `Groups` entries without members are ignored and removed on save, so undo needs no special handling). Decision: lazy prune.
- Copy/paste/array/mirror clones: set `GroupId = 0` on clones (find the single clone helper in `EntityTransform.cs`/`EditCommands.cs`).
- `Workspace.Select` stays raw. `Workspace.SelectExpanded(entities)` = `Select(ExpandGroups(...))` used by the view.
- Tests (`GroupTests.cs`): group/ungroup with undo and redo; entity moved to a new group leaves the old one; expansion across layers; save/load round trip; clones are ungrouped; deleting all members hides the group from `Groups` on save.
- Verify: full tests; commit "Core: entity groups (T2)".

### T3 Core: MOP sources by group
- `Model/Machining.cs`: `Mop.GroupIds` (List<int>); `Mop.SourceIds(Drawing)` = PrimitiveIds then members of GroupIds, distinct; `MissingSources` also reports missing group ids (as negative? keep separate: `MissingGroups(drawing)`).
- Generators `Cam/SourceShapes.cs`, `DrillGenerator.cs`, `Profile3DGenerator.cs`: iterate `mop.SourceIds(drawing)`; warning "Source group N no longer exists." for missing groups (shared helper in `SourceShapes`: `SourceWarnings(drawing, mop, warnings)`).
- `Io/MachiningJson.cs`: write/read `groupIds` (omit when empty).
- `Session/Workspace.cs` `AddMop(type, sources)`: sources that cover whole groups go to `GroupIds`, the rest to `PrimitiveIds` (the group of an entity is "whole" when all its members are in `sources`).
- `Session/PropertyRows.cs`: "Group IDs" row next to "Primitive IDs" (advanced), same parser.
- Tests (`GroupMopTests.cs`): profile MOP on a group of two rectangles produces two toolpath shapes; adding a third rectangle to the group changes the result on regeneration; partial selection of a group does not reference it (cannot happen in the view, but through the API: entities go individually); save/load keeps `groupIds`; a deleted group gives the warning; hidden members are still machined.
- Verify: full tests; commit "Core: MOP sources by group (T3)".

### T4 App: Browser, commands, view
- `App/DrawingTree.cs`: eye on entity and group nodes (extend the `on` switch: `Entity e => e.Visible`, `EntityGroup g => members any visible`); dim text for hidden entities; new top-level node "Groups" (only when groups exist) with group nodes (icon `node.group`, member count in the label) whose children are member entity nodes; entity labels unchanged. Selecting a group node selects all its members in the view (`Workspace.Select(members)`); selecting an entity node selects only it.
- `App/MainWindow.Tree.cs`: context menus: entity (Hide/Show, Group selected when >1, Ungroup when grouped), group (Hide/Show, Ungroup, Rename F2, Delete); rename of a group via the existing rename mechanism (`TreeCommands`).
- `App/MainWindow.Commands.cs`: `edit.group` ("Group", Ctrl+G) and `edit.ungroup` ("Ungroup", Ctrl+Shift+G) in `CadEditIds` (blocked in Machining; check Ctrl+G does not clash with "Snap to Grid" Ctrl+G in the View menu: the spec says Snap to Grid is Ctrl+G, so use Ctrl+Shift+G for Group and Ctrl+Alt+G for Ungroup, or look up free gestures in the code first; record the final choice in the implemented doc); both in the Edit menu and the Design workspace Modify group; `edit.toggleVisible` (Space) works for entities selected in the view and for tree nodes; hiding the selection clears nothing.
- `App/ViewportControl.cs`: click and rectangle selection use `Workspace.SelectExpanded` (whole group); Ctrl-click toggles the whole group; `ToggleSelection` expands too.
- Icons: `node.group`, `edit.group`, `edit.ungroup` in `Icons.cs` (Material Design Icons paths; every id must have an icon: `IconTests`).
- `PropertyGrid`/Inspector: group node shows Name, Visible (derived), Number of Entities (read-only) via `PropertyRows` (add a group row builder).
- Verify: build clean, full tests; commit "App: groups and entity visibility in the Browser and view (T4)".

### T5 App: GUI verification and fixes
- Xvfb checks (Design): draw 3 rectangles, select all, Group, click one in the view (all selected), Browser shows Groups node and members, eye on a member hides only it, eye on the group hides all, Space toggles, Ungroup, undo/redo. (Machining): CAD buttons Group/Ungroup disabled, group selectable, add Profile MOP on a selected group, Generate shows toolpaths for all members, hiding an entity keeps its toolpath. Save, reopen: groups and visibility kept.
- Fix whatever the checks reveal (separate small fixes inside this task); toolbox "+" picker and Ctrl+K search list Group, Ungroup, Hide/Show Selected.
- Commit "App: GUI fixes for groups and visibility (T5)" only if there are changes; otherwise note the result in `active_task.md`.

### T6 Specify
- `specs/implemented/`: update `document-session.md` or the relevant document-model delivery doc (find with `grep -l "Layers" specs/implemented`), `ui-shell.md` (Browser: eye on entities and groups, Groups node, commands and shortcuts, selection of groups), `cam-p1-operations.md` (MOP sources by group). Mark the design requirements `[X]` with Implemented links; update `specs/specs.md` entries (keywords stay ten per entry) and `specs/project-context.md` only if orientation changed (one line in the Operating Model: MOPs reference entities or groups by ID).
- Decision record `specs/decisions/2026-10-08-<HHMM>-document-groups-membership-by-id-mop-group-sources-visibility-display-only.md` (five keyword words after the topic; sections Decision Summary, Context, Changes Made, Decisions And Rationale): membership on the entity (single owner, no nesting), MOP stores group ids resolved at generation, hiding is display-only, lazy prune.
- Verify: full tests pass; links and index checked; `active_task.md` `Status: completed`; commit.

## Dependencies

T0 -> T1 -> T2 -> T3 -> T4 -> T5 -> T6.
