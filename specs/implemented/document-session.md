# Document and session

WHAT: The drawing document, its file format, the Workspace session that all edits go through, and DXF import/export.
HOW: `CamAll.Core` holds all logic (no UI types); the App only binds it. Every document change is one undo step through `Workspace.Do`/`Apply(ChangeSet)`.

## Scope

P1 delivered. Not delivered: 3DS/RAW/STL/STEP/Gerber/gcode import, bitmap and mesh entities, scripting.

## Behavior and Contracts

- Hierarchy Drawing -> Layers -> Entities and Drawing -> Machining -> Parts -> MOPs; MOPs reference entities by ID, so edits that keep the ID (Replace, move to layer) keep the MOP valid.
- Drawing files are deterministic JSON (`.camall`); Z up, degrees, bulge = tan(sweep/4). MOP property values, Auto/Default states and cached resolved defaults are stored per MOP.
- `Workspace` owns the drawing, selection, undo/redo, toolpaths, messages (filtered by diagnostic level), libraries and options. Events: `Changed`, `SelectionChanged`, `MessageAdded`, `LibrariesChanged`.
- Tree commands (`TreeCommands`): new/active/hidden layers, move to layer, rename, Parts, MOP move and order, MOP clipboard (`{"camallMops": [...]}` JSON), Paste format (copies property values and style, keeps name, source IDs, start point).
- DXF: reader for common 2D entities and layers/colors; writer emits AC1009. Mesh, HATCH and 3DFACE entities are skipped. Rotated or scaled text is exported as outline polylines.
- New drawings come from the configured template, falling back to an empty drawing with a warning.

## Integration and Constraints

- Libraries are system-wide and not undoable; edits are tracked as modified and written by Tools - Save settings.
- Machining node shows an empty property grid. Three-point 3D move is P2.

## References

- `src/CamAll.Core/Model/`, `src/CamAll.Core/Session/Workspace.cs`, `TreeCommands.cs`, `src/CamAll.Core/Io/`
- Design: [document-model.md](../design/document-model.md), [io-formats.md](../design/io-formats.md)
- Tests: `tests/CamAll.Tests/TreeCommandTests.cs`, `AcceptanceTests.cs`
