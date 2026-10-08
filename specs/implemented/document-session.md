# Document and session

WHAT: The drawing document, its file format, the Workspace session that all edits go through, and DXF import/export.
HOW: `CutSense.Core` holds all logic (no UI types); the App only binds it. Every document change is one undo step through `Workspace.Do`/`Apply(ChangeSet)`.

## Scope

P1 delivered. Not delivered: 3DS/RAW/STL/STEP/Gerber/gcode import, bitmap and mesh entities, scripting.

## Behavior and Contracts

- Hierarchy Drawing -> Layers -> Entities and Drawing -> Machining -> Parts -> MOPs; MOPs reference entities by ID, so edits that keep the ID (Replace, move to layer) keep the MOP valid.
- Drawing files are deterministic JSON (`.cts`); Z up, degrees, bulge = tan(sweep/4). MOP property values, Own/Inherited states (own values only are stored) and cached resolved defaults are stored per MOP.
- `Workspace` owns the drawing, selection, undo/redo, toolpaths, messages (filtered by diagnostic level), libraries and options. Events: `Changed`, `SelectionChanged`, `MessageAdded`, `LibrariesChanged`.
- Stable IDs: layers, Parts and MOPs have an integer `Id` (like entities and groups), saved in the file with the counters `lastLayerId`, `lastPartId`, `lastMopId`; assigned by `Drawing.Register(Layer)` and `Machining.Register(Part|Mop)` where objects are added, kept by rename, move and undo, never reused; a pasted MOP gets a new ID.
- Tree commands (`TreeCommands`): new/active/hidden layers, move to layer, rename, Parts, MOP move and order, MOP clipboard (`{"cutsenseMops": [...]}` JSON), Paste format (copies property values and preset, keeps name, source IDs, start point).
- DXF: reader for common 2D entities and layers/colors; writer emits AC1009. Mesh, HATCH and 3DFACE entities are skipped. Rotated or scaled text is exported as outline polylines.
- New drawings come from the configured template, falling back to an empty drawing with a warning.

### Groups and entity visibility

- `Entity.Visible` (default true, saved only when false) is display-only: hidden entities (or on a hidden layer) are not drawn, picked, snapped to, printed or exported (DXF, STL); MOPs still generate from them. Toggling is one undo step, allowed in every workspace.
- A group (`EntityGroup`, `Drawing.Groups`) is membership stored as `Entity.GroupId`: one level, may span layers, ids never reused, memberless groups are not saved, unknown ids in a file read as ungrouped. Copies and clones are ungrouped; replacements (move, etc.) keep the group. `GroupCommands`: Group (needs 2+ entities; moves members out of old groups), Ungroup (dissolves whole groups), `Expand` (selection plus group members); all undoable.
- Selection by click or box expands to the whole group. Hiding a group hides its members; deleting a selected group deletes its members.
- MOPs hold `GroupIds` beside entity ids; `SourceShapes` resolves current members at each generation. A missing group warns like a missing entity.
- Gestures: Group Ctrl+Shift+G, Ungroup Ctrl+Alt+G (Ctrl+G stays Snap to Grid), Hide/Show Space (view focus only, as plain keys). Group/Ungroup are CAD edits, disabled in Machining (by `CadEditIds` gating, not GUI-tested).
- Browser: top-level Groups node (tag `"Groups"`) with group nodes (eye, member count, F2 rename, members as children); eye on every entity node; selecting a group node selects its members. Inspector shows Visible for entities and groups.

## Integration and Constraints

- Libraries are system-wide and not undoable; edits are tracked as modified and written by Tools - Save settings.
- Machining node shows its property grid. Three-point 3D move is P2.

## References

- `src/CutSense.Core/Model/`, `src/CutSense.Core/Session/Workspace.cs`, `TreeCommands.cs`, `GroupCommands.cs`, `src/CutSense.Core/Model/EntityGroup.cs`, `src/CutSense.Core/Io/`
- Design: [document-model.md](../design/document-model.md), [io-formats.md](../design/io-formats.md)
- Tests: `tests/CutSense.Tests/TreeCommandTests.cs`, `AcceptanceTests.cs`, `GroupTests.cs`
