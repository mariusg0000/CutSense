# Plan: MOP parameters redesign (presets, tool from library, simple inspector)

## Objective

Make MOP parameters simple, intuitive and ergonomic:
- one input per field, with no state buttons;
- presets instead of CAM styles;
- the tool picked from the library, with its data shown as read-only info;
- only the relevant fields, in working order;
- for V-Carve, flat clearing with a separate flat tool picked from the library.

## Agreed decisions (2026-10-08)

- **Preset replaces Style.**
  - A preset is a named set of MOP values. It is chosen only on the MOP.
  - The Part and Machining style levels go away, and so do style parents, the default style and style library search by material.
  - Inspector actions: **Save as preset** (the MOP's own values become a new preset) and **Update preset** (writes them into the current preset).
- **Two states per field: Own value or Inherited.**
  - Inherited resolves to the preset value, else the computed (auto) value, else the schema default.
  - An inherited field is empty and shows the value it will use as grey placeholder text.
  - Typing a value makes it Own. A ● next to the label marks Own fields; clicking the ● or clearing the text returns the field to Inherited.
  - Default and Auto merge into Inherited.
  - The resolved-value cache in the file and its conflict prompt stay as they are (existing invariant: a file opens the same without the system libraries).
- **Tool from the library.**
  - A **Tool** dropdown lists the tools of the machining's tool library, filtered by operation:
    - V-Carve: V-cutters only.
    - Lathe: lathe tools only.
    - Other operations: all tools except lathe tools.
  - Under it, a read-only info line shows diameter, profile, vee angle and flutes.
  - The MOP properties Tool Diameter, Tool Profile and Tool Vee Angle are removed.
  - The Part and Machining tool defaults (number, diameter, profile) are removed. Machining keeps the Tool Library choice, as a dropdown.
  - A new MOP takes the preset's tool, else the first matching tool in the library.
  - A MOP with no tool, or a tool missing from the library, gives an error that names the problem.
- **V-Carve flat clearing.**
  - **Flat Clearing Tool** (None or a non-V tool from the library) replaces Flat Bottom Clearing; Same Tool is removed.
  - When a tool is chosen, the same MOP emits after the V pass a second toolpath with that tool, with a tool change.
  - Simple mode: it clears the flat areas left by the cutter-reach clamp.
  - Advanced mode: it clears the inset interior.
  - Female inlay: it clears the floor. With None, a warning says the floor is not cleared.
  - Flat Areas to Geometry stays as the manual alternative.
- **Inspector layout.**
  - Sections in working order: Tool, Depth, the operation's own fields, Feeds and speeds, then **More** (collapsed).
  - Fields appear only when relevant:
    - Target Depth in V-Carve Advanced mode.
    - Inlay Margin and Inlay Gap when Inlay is not None.
    - Flat Clearing StepOver when a Flat Clearing Tool is set.
  - A choice with 2-3 options is a segmented button.
  - Inputs are narrow, right-aligned and show units (mm, mm/min, rpm, %).
  - Help is an ⓘ tooltip; the help box at the bottom goes away for MOPs.
  - Labels are plain: "Inlay: None / Female (pocket) / Male (plug)".
  - The generic property grid stays for entities, Part, Machining and settings.
- **No mock-up.** Project Status development: files are transformed directly, with no migration code.

## Tasks

### T0 Design specs  [X]
- Update the design specs:
  - `specs/design/document-model.md`: property states and resolution.
  - `specs/design/cam-styles-libraries.md`: becomes the presets and tool libraries part.
  - `specs/design/cam-operations-common.md`: the parameter model, tool selection and the common properties matrix.
  - `specs/design/ui-workspace.md`: Inspector for MOPs.
  - `specs/design/cam-operations-vcarve.md`: Flat Clearing Tool, Inlay labels and the applicable properties.
  - `specs/design/gcode-output.md`: second tool inside one MOP.
- Progress `[ ]`, approval 2026-10-08, rationale for each.

### T1 Core: presets and two-state properties  [ ]
- `Model/PropertySet.cs`: `enum PropState { Inherit, Value }`.
- `Model/Styles.cs` becomes `Model/Presets.cs`: `Preset { Name, Properties }`, `PresetLibrary { Name, Presets }` and `PresetResolver.Find(name)`. No parent, no default preset, no search order.
- `Model/MopContext.cs`: `ResolveWithSource` returns Own value, else preset value (`Preset:<name>`), else Auto, else Schema.
- `Model/Machining.cs`:
  - `Mop.Style` becomes `Mop.Preset`.
  - Style, StyleLibrary and the tool default fields are removed from Part and Machining.
  - Machining keeps `ToolLibrary`.
- `Model/PropertyCache.cs`: keep its behavior. The `StyleName` field becomes `PresetName`.
- IO:
  - `Io/MachiningJson.cs`: the MOP key `preset`; the dropped keys are removed.
  - `Io/LibraryFiles.cs`: `.campresets` files with a `presets` array.
  - `Io/SystemFolder.cs`: subfolder `presets`; shipped presets in place of the shipped styles, with no tool diameter values.
- Workspace and session:
  - `Session/Workspace.cs`, `Session/LibraryRows.cs`, `Session/TreeCommands.cs`, `Session/DocumentSnapshot.cs`: renamed calls.
  - Workspace commands: `SavePreset(mop, library, name)` (copies the MOP's own values) and `UpdatePreset(mop)`, both undoable.
- `Post/GcodeProducer.cs` (`GcodeLibraries.Presets`), `Agent/CamTools.cs` and `Agent/ReadTools.cs`: preset in place of style.
- Tests:
  - Update the tests that use styles or states (`LibraryTests`, `MachiningTests`, `LibraryEditTests`, `WorkspaceTests` and others found by build errors).
  - New cases:
    - Resolution order Own > Preset > Auto > Schema.
    - Save as preset copies only the Own values.
    - Update preset changes the preset.
    - A missing preset keeps the cached values.

### T2 Core: tool from the library  [ ]
- `Model/MopSchema.cs`: remove `ToolDiameter`, `ToolProfile` and `ToolVeeAngle`. `ToolNumber` stays as the stored tool choice ("Tool").
- `Model/MopContext.cs` `ResolveTool`: library entry by MOP tool number only. With no library or no entry, the error is "Error: choose a tool from the library" or "Error: tool T<n> is not in library '<lib>'".
- Generators that read the removed properties now take the resolved tool:
  - Diameter and profile everywhere.
  - Vee angle in `VCarveGenerator` and in the simulator tool map (`App/MainWindow.Simulator.cs`).
- New MOP: the preset's tool, else the first matching tool (`Workspace` insert-MOP path).
- `ToolFilter.Matches(MopType, Tool)`: V-Carve takes V-cutters; Lathe takes Lathe tools; the other types take all tools except Lathe.
- Tests:
  - A test helper builds a tool library (mm) with an end mill of 6, a V of 90° Ø12, a V of 60° Ø6, a drill of 3 and a lathe tool.
  - The tests that set `MopProp.ToolDiameter`, `ToolProfile` or `ToolVeeAngle` now pick a tool number from it.
  - New cases:
    - Filter per MOP type.
    - Missing-tool errors.
    - A new V-Carve MOP gets the first V cutter.

### T3 Core: V-Carve Flat Clearing Tool  [ ]
- `Cam/Options.cs`: remove `FlatBottomClearing`.
- Schema:
  - `FlatClearingTool` (tool number, 0 = None) for V-Carve.
  - `FlatClearingStepOver` is now a fraction of the flat tool's diameter.
- `Cam/Toolpath.cs`: `Toolpath.FollowUp` (an optional second toolpath) with its `ToolNumber`.
- `Cam/VCarveGenerator.cs`:
  - The flat-area clearing rings use the flat tool's radius. The cleared region is Simple's clamp flats, Advanced's inset region or the Female floor, inset by the flat tool radius.
  - The rings go into `FollowUp`, at the flat floor depth.
  - Female with None gives the warning.
  - Update the header comment.
- `Post/GcodeProducer.cs`: a MOP with `FollowUp` gives two jobs. The second has its own tool number, so a tool change is emitted.
- Viewport and simulator: the follow-up path is drawn, and the simulator maps its tool.
- Tests:
  - A 20 x 40 rectangle with Simple and a 90° Ø6 V cutter (reach 3) and a 3 mm end mill: the second toolpath covers (5, 20) at Z -3, and the gcode has T<v> then T<flat>.
  - Advanced, 30 wide, depth 3 and a 4 mm end mill: the clearing covers the centre at Z -3 and stays inside the 24 wide inset.
  - Female with None gives the warning.
- Update `AcceptanceTests` Scenario9 to the flat tool.

### T4 Core: inspector row model for MOPs  [ ]
- `Session/PropertyRow.cs`:
  - `RowKind.Segmented` and `RowKind.Info`.
  - New members: `Unit`, `Visible` (Func<bool>), `Placeholder` (the inherited value text), `IsOwn` (Func<bool>), `Reset` (Action) and `Section`.
  - Remove the state menu members (`HasState`, `GetState`/`SetState` and `Inherited`).
- `Session/PropertyRows.cs` MOP rows:
  - **Preset** row with the choices of all presets ("" = none).
  - **Tool** row (filtered library tools shown by name) and a read-only info row.
  - Section order Tool, Depth, the operation's fields, Feeds and speeds, More. The former Advanced set goes to More.
  - Segmented kind for enums with ≤ 3 values.
  - Units per property, `Visible` rules (as in the decisions), and an empty-text commit that resets to Inherited.
  - Multi-selection (`Common`) keeps working on the new rows.
- `Session/MopHelp.cs`: rewrite the texts in plain words (Preset, Tool, Inlay, Flat Clearing Tool, V-Carve Mode and others).
- Tests: rows for a V-Carve MOP:
  - Order and visibility in Simple and Advanced.
  - The tool choices are only V cutters.
  - The info row text.
  - Clearing a field resets it.
  - The placeholder shows the preset value.

### T5 App: MOP inspector  [ ]
- New `App/MopInspector.cs`:
  - Header: name and Enabled.
  - Preset dropdown, with the Save as preset and Update preset buttons (the save asks for a name and a library).
  - Sections with headers; More is collapsed (state remembered).
  - Rows: label (● when Own, a click resets), a narrow right-aligned input with a placeholder and a unit, ⓘ help tooltip, segmented buttons and info text.
  - Errors stay under the row, as now.
- `App/MainWindow.Panels.cs`: MOP selections use `MopInspector`; the others use `PropertyGrid`.
- `App/PropertyGrid.cs`: remove the state button, reset button and style hint code.
- System tab (`App/MainWindow.Tools.cs`): "CAM Styles" becomes "Presets" (list, rename, delete, values view).

### T6 Data transform  [ ]
- Back up to `~/CamAll-backup-2026-10-08/` the following:
  - `~/.config/CamAll/styles`.
  - `~/.config/CamAll/tools`.
  - `~/Untitled.camall`.
  - The project's `.camall` samples and test fixtures.
- Convert the following:
  - `styles/*.camstyles` become `presets/*.campresets`: the named styles become presets, the default style and the tool values are dropped.
  - `.camall` files: the MOP `style` key becomes `preset`; the Part and Machining style and tool-default keys are dropped.
  - Property states: Default and Auto become Inherit.
  - The tool values become the matching library tool number. When no tool matches, a tool is added to the library.
  - V-Carve `FlatBottomClearing` is dropped (`SameTool` becomes None, which gives the warning).
- Verify that the converted files open, then remove the superseded `styles` folder.

### T7 Verify  [ ]
- Build; the full suite via test-runner.
- App: on the "A" document, the V-Carve inspector in Simple and Advanced:
  - Tool dropdown with library V cutters.
  - Info line.
  - Preset save/update.
  - Flat Clearing Tool with an end mill.
  - Screenshots, plus the simulator showing both tools.

### T8 Specs  [ ]
- `specs/implemented/` (`cam-p1-operations.md`, `document-session.md`, `ui-shell.md`, `gcode-output.md`).
- Design marks `[X]`.
- `specs/specs.md`.
- Decision record (presets on the MOP only, two states, tool from library, flat tool in the V-Carve MOP, MOP inspector).
- `specs/project-context.md` (Operating Model: the resolution chain).

## Dependencies

T0 -> T1 -> T2 -> T3 -> T4 -> T5 -> T6 -> T7 -> T8.

## Verification

- Core tests via `dotnet test` (filtered) per task; full suite via test-runner at T7; all pass.
- App screenshots at T7.

## Process

- Working context: `plan.md`, `active_task.md`. Each task close: tests pass, specs (T8 for implemented; T0 for design), update plan and active_task, commit on main, compaction.
