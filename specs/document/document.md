# Document

WHAT: Drawing document model, session operations, native file, properties and property cache.
HOW: `Drawing` root holds layers, groups and `Machining`; `Workspace` owns session state, undo, save/open and clipboard operations.

## Scope

- In scope: drawing/new/template behaviour, stable IDs, layers, tree/session operations, visibility/locking rules for selection/picking/snap, two-state properties, property cache core, native `.cts` file, save/backups/recent/undo/clipboard.
- Entity/group model details: [entities](../cad/entities.md). Group facts here limited to document/session behaviour; rationale not duplicated.
- Options/defaults: [config](../config/config.md).
- Browser/view gestures, drag bars, splitter, focus-scroll: [workspace](../ui/workspace.md).
- Import/export formats: [io](../io/io.md).

## Requirements

### [X] Drawing root and new drawing defaults
`Drawing` created with `Default` layer; `Workspace.NewDrawing` sets active layer colour from `Options.DefaultLayerColor` and adds one `Part` via `Machining.AddPart`. `Machining.AddMop` / `Workspace.AddMop` create a `Part` when none exists.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`Drawing`), `src/CutSense.Core/Session/Workspace.cs` (`NewDrawing`), `src/CutSense.Core/Model/Machining.cs` (`AddMop`)

### [X] Stable entity, layer, group, part and MOP IDs
Entities: positive IDs assigned by `Drawing.AddEntity` when `Id=0`; duplicate existing ID rejected; counter persisted as `lastEntityId`. Layers/groups/parts/MOPs: `Drawing.Register(Layer)`, `Machining.Register(Part)`, `Machining.Register(Mop)` assign when `Id=0`, keep existing IDs, advance persisted counters (`lastLayerId`, `lastGroupId`, `lastPartId`, `lastMopId`); IDs never reused, kept by rename/move/undo. Pasted MOPs get new IDs; converted/cloned new entities (`Id=0`) get fresh ID when added. Entity display label: `TypeName (Id)`, e.g. `Circle (1)`.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`AddEntity`), `src/CutSense.Core/Model/Drawing.cs` (`Register`), `src/CutSense.Core/Model/Machining.cs` (`Register`), `src/CutSense.Core/Model/Entities.cs` (`Label`), `tests/CutSense.Tests/ModelTests.cs` (`EntityIds_AreUniquePositiveAndNeverReused`), `tests/CutSense.Tests/FileTests.cs` (`Ids_AreNotReusedAfterReload`)

### [X] MOP source references and missing-source warnings
MOP sources stored as `Mop.PrimitiveIds` plus `Mop.GroupIds`; `Mop.SourceIds` resolves group members at use time; `Mop.MissingSources` / `Mop.MissingGroups` report dead references. `SourceShapes.Collect` warns per missing entity/group and `{mop.Name}: no valid source shapes.` when result empty. Primitive IDs editable as comma-separated text in MOP property rows (Advanced, More section).
Sources: `src/CutSense.Core/Model/Machining.cs` (`SourceIds`), `src/CutSense.Core/Model/Machining.cs` (`MissingSources`), `src/CutSense.Core/Cam/SourceShapes.cs` (`Collect`), `src/CutSense.Core/Session/PropertyRows.cs` (`For`)

### [X] Drawing properties persisted and editable
Persisted in `.cts` root: `Name`, `Tag`, `Script`, `Units`, display flags `ShowToolpaths`, `ShowRapids`, `ShowDirectionVectors`, `ShowToolpathNormals`, `ShowCutWidths`, `ShowNests`, `ShowStock`, `ToolpathVisibility`, `CacheConflictAction`, ID counters, groups, active layer. Editable via drawing property rows.
Sources: `src/CutSense.Core/Io/DrawingFile.cs` (`ToJson`), `src/CutSense.Core/Model/Drawing.cs` (`Drawing`), `src/CutSense.Core/Session/PropertyRows.cs` (`For`)

### [X] Units switching leaves coordinates unchanged
Switching drawing units changes units only; coordinate numbers unchanged. User asked whether new units become default for new drawings; Yes sets `Options.DrawingUnits`, No keeps current drawing only.
Sources: `src/CutSense.App/MainWindow.Tools.cs` (`SwitchUnits`), `tests/CutSense.Tests/ModelTests.cs` (`UnitChange_LeavesCoordinatesUnchanged`)

### [X] Units-dependent defaults: grid, tool library, fast plunge
Grid selected by units via `Options.GridFor`; tool library name resolved by drawing units via `MopContext.ToolLibraryName` / `Workspace.ToolsFor`; fast plunge default when `FastPlungeHeight=-1`: mm `0.1`, inch `0.004` in `GcodePost.PlungeHeight`.
Sources: `src/CutSense.Core/Session/Options.cs` (`GridFor`), `src/CutSense.Core/Model/MopContext.cs` (`ToolLibraryName`), `src/CutSense.Core/Post/GcodePost.cs` (`PlungeHeight`)

### [ ] Number formats follow drawing units
Description: Post/MOP number pattern currently pattern-only (`NumberFormat`); no units-based scaling found in code.
Acceptance: Given drawing units, generated numeric output uses units-appropriate pattern/scale; switching units without coordinate change produces expected formatting difference; coordinates themselves unchanged.

### [X] Layer model and active layer
Layer fields: `Name`, `Color`, `Alpha=1`, `PenWidth`, `Visible=true`, `Locked`, `Tag`, `Script`, `EntityCount`. Exactly one `ActiveLayer`; active layer may be hidden; removing last layer throws.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`Layer`), `src/CutSense.Core/Model/Drawing.cs` (`AddLayer`), `src/CutSense.Core/Model/Drawing.cs` (`RemoveLayer`)

### [X] Tree/session operations for layers, parts and MOPs
Implemented session operations: add/set-active layer, hide all but/show all layers, move entity to layer, rename node, add part, set active part, move MOP between parts/within part, nudge MOP order. Clear layer deletes layer entities via `Workspace.DeleteEntities` as undoable operation; `UndoStack.ClearLayer` exists in core.
Sources: `src/CutSense.Core/Session/TreeCommands.cs` (`TreeCommands`), `src/CutSense.Core/Session/Workspace.cs` (`DeleteEntities`), `src/CutSense.Core/Model/UndoStack.cs` (`ClearLayer`)

### [X] Hidden/locked core rules for selection, picking, snap and extents
`Drawing.VisibleEntities` = entities on visible layers with `Entity.Visible=true`; `VisibleExtents` derives from visible entities. `Workspace.SelectAll` excludes hidden/locked layers and invisible entities. `Picking.Pick`/`Picking.Inside` skip hidden and locked layers and invisible entities. `Picking.Snap` uses `VisibleEntities`, so locked layers still offer snap targets.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`VisibleEntities`), `src/CutSense.Core/Model/Drawing.cs` (`VisibleExtents`), `src/CutSense.Core/Session/Workspace.cs` (`SelectAll`), `src/CutSense.Core/Session/Picking.cs` (`Pick`), `src/CutSense.Core/Session/Picking.cs` (`Snap`)

### [X] Entity visibility toggle and persistence
`Entity.Visible` defaults `true`; `Workspace.ToggleVisible` toggles layers/entities/groups as undoable operation. Native file writes `visible` only when `false`.
Sources: `src/CutSense.Core/Model/Entities.cs` (`Entity`), `src/CutSense.Core/Session/Workspace.cs` (`ToggleVisible`), `src/CutSense.Core/Io/DrawingFile.cs` (`EntityToJson`)

### [X] Groups in document/session behaviour
Brief facts only; full model/rationale in [entities](../cad/entities.md). Membership via `Entity.GroupId`, max one group per entity, layer-spanning, one level. `GroupCommands.Group` requires at least 2 entities, moves members out of old groups; `Ungroup` dissolves whole groups; `Expand` adds all members. Group IDs never reused; memberless groups not saved; unknown group ID in file reads ungrouped; `EntityTransform.Copy` returns ungrouped copy with Id 0. `Workspace.SelectExpanded`/`ToggleSelection` operate on whole group. MOP `GroupIds` resolve at generation; missing groups warn.
Sources: `src/CutSense.Core/Model/Entities.cs` (`GroupId`), `src/CutSense.Core/Session/GroupCommands.cs` (`Group`), `src/CutSense.Core/Session/GroupCommands.cs` (`Ungroup`), `src/CutSense.Core/Session/GroupCommands.cs` (`Expand`), `src/CutSense.Core/Session/Workspace.cs` (`SelectExpanded`), `src/CutSense.Core/Model/Machining.cs` (`SourceIds`), `src/CutSense.Core/Model/EntityTransform.cs` (`Copy`)

### [X] Two-state properties: Inherit / Value, Basic / Advanced filtering
`PropState { Inherit, Value }`; missing slot = Inherit with no cache. `PropertySet.Effective` = explicit `Value` else `Cached`. `SetValue`/`SetInherit`/`SetCached` mutate slot state. Inherited resolution: Own > Preset > Auto (stock-derived `StockSurface`/`TargetDepth`) > Schema default (`MopContext.ResolveWithSource`); Auto is fallback, not a state. `PropertyRows.Visible(rows, advanced)`: Basic view hides Advanced rows unless explicit value present. `Mop.ResetToDefaults` resets all properties to Inherit.
Sources: `src/CutSense.Core/Model/PropertySet.cs` (`PropertySet`), `src/CutSense.Core/Model/PropertySet.cs` (`Effective`), `src/CutSense.Core/Model/MopContext.cs` (`ResolveWithSource`), `src/CutSense.Core/Session/PropertyRows.cs` (`Visible`), `src/CutSense.Core/Model/Machining.cs` (`ResetToDefaults`)

### [X] Property cache core logic and storage
Slots store `Cached`. `MachiningJson.MopToJson` persists MOP properties including cached values via property-set JSON. `PropertyCache.Update`: `Value` untouched; first value or unchanged value stored without asking; preset `CacheConflictAction` or ask callback decides changes; UseNew updates cache, UseExisting converts old cache to explicit `Value`, Cancel returns `false` leaving Inherit with old cache. `MopContext.UpdateCache` applies update to all inherited properties of MOP type.
Sources: `src/CutSense.Core/Model/PropertyCache.cs` (`Update`), `src/CutSense.Core/Model/MopContext.cs` (`UpdateCache`), `src/CutSense.Core/Io/MachiningJson.cs` (`MopToJson`), `src/CutSense.Core/Model/PropertySet.cs` (`SetCached`)

### [ ] Property-cache conflict dialog wiring in generation/load flow
Description: `PropertyCache.Update` / `MopContext.UpdateCache` implemented and tested, but no production caller found in `src/` (only tests). Conflict dialog, same-action-for-all handling and cancel behaviour not wired into regeneration/open flow.
Acceptance: On regeneration/open, changed inherited values follow cache rules; conflict shows dialog unless drawing `CacheConflictAction` preset applies; same-for-all remembered for session run; Cancel leaves property Inherit with old cache and reports no update for that property.

### [X] New drawing from configured template
`Workspace.New` uses `FromTemplate()` ?? `NewDrawing(units)`. Template from `Options.DrawingTemplate`; loaded template `Name=""`, ensures a `Part`. Load failures (`IOException`/`FileFormatException`/`JsonException`) log warning and fall back to empty drawing. `FilePath=null`, so Save prompts for new path; template file itself not modified by load.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`New`), `src/CutSense.Core/Session/Workspace.cs` (`FromTemplate`), `src/CutSense.Core/Session/Workspace.cs` (`NewDrawing`)

### [ ] File-New template chooser from templates folder
Description: No chooser in templates folder found; template selection currently only via `DrawingTemplate` option.
Acceptance: File > New offers templates from system `templates` folder; chosen template becomes new drawing with empty name and no file path.

### [ ] Template applied when opening non-native files
Description: Non-native open paths (DXF import, mesh, gcode) currently create drawing from `Options.DrawingUnits`/reader defaults, without configured template.
Acceptance: Opening non-native file applies configured drawing template when set, matching native-new behaviour; fallback warning on unreadable template.

### [P] Shipped nameplate sample template
Description: Shipped sample template with nameplate content not present; `SystemFolder.EnsureCreated` ships presets/tools/posts only.
Acceptance: Fresh system folder contains usable nameplate sample template in `templates` or `samples`, loadable as new drawing.
Postponed: P3 sample content, no code blocker.

### [X] Native `.cts` format version 1.0, deterministic output, unknown data preserved
`DrawingFile.MajorVersion=1`, `MinorVersion=0`; UTF-8 JSON; sorted keys, invariant numbers, `\n`; unchanged drawing save/load/save byte-identical. Unknown properties kept in `Extra` and written back. Newer major version rejected; newer minor version loads. Content includes stock, MOP slots including cached values, primitive/group IDs.
Sources: `src/CutSense.Core/Io/DrawingFile.cs` (`DrawingFile`), `src/CutSense.Core/Io/DrawingFile.cs` (`ToJson`), `src/CutSense.Core/Io/DrawingFile.cs` (`Load`), `tests/CutSense.Tests/FileTests.cs` (`SaveLoadSave_IsByteIdentical_AndKeepsContent`), `tests/CutSense.Tests/FileTests.cs` (`NewerMajorVersion_IsRejected_NewerMinorLoads`)

### [X] Bitmap path rebasing on save/load
On save, bitmap entities rebased relative to target file folder (`Workspace.Save`); on load/replace, `BaseDirectory` set from drawing file folder.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`Save`), `src/CutSense.Core/Model/BitmapEntity.cs` (`Rebase`)

### [ ] Identical generation without system libraries
Description: Legacy acceptance unverified: regenerating toolpaths/gcode from saved drawing without system libraries present may differ because cached values exist but library-dependent resolution cannot run identically.
Acceptance: Drawing saved with caches regenerates identical toolpaths/gcode in clean system folder without libraries; missing-library case reports clear warning if identical regeneration impossible.

### [X] Save, backups, recent files, unsaved-changes prompt
`Workspace.Save` delegates to `DrawingFile.Save(path, Backups)`; save is atomic via `.tmp` then move, after `Backups.Rotate` keeps `.b1` newest … `.bN`, default count from `FileBackups=2`. `Workspace.Title` appends ` *` when dirty. Closing/new/open with unsaved changes prompts Save/Discard/Cancel (`ConfirmDiscard`). Recent files: `Options.AddRecent` max 8, remembered on open/save, plus last folder.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`Save`), `src/CutSense.Core/Io/DrawingFile.cs` (`Save`), `src/CutSense.Core/Io/DrawingFile.cs` (`Rotate`), `src/CutSense.Core/Session/Workspace.cs` (`Title`), `src/CutSense.App/MainWindow.Files.cs` (`ConfirmDiscard`), `src/CutSense.Core/Session/Options.cs` (`AddRecent`)

### [X] Undo/redo with configured depth
`Workspace.Do` / `Workspace.Apply(ChangeSet)` execute as one undo step; `UndoStack` depth default 100, startup sets `Undo.Depth = Math.Max(1, options.UndoDepth)`.
Sources: `src/CutSense.Core/Session/Workspace.cs` (`Do`), `src/CutSense.Core/Session/Workspace.cs` (`Apply`), `src/CutSense.Core/Model/UndoStack.cs` (`UndoStack`), `src/CutSense.App/Startup.cs` (`Apply`)

### [X] Entity and MOP clipboard, PasteFormat
Entities: `EditCommands.CopyText` serialises copied entities as drawing-file text; `EditCommands.Paste` adds entities from clipboard text to active layer with fresh IDs. MOPs: `TreeCommands.CopyMopsText` (`{"cutsenseMops":[...]}`), `ParseMops`, `PasteMops` (pasted MOPs new IDs), `PasteFormat` copies property slots only, only properties target MOP type has, plus `Preset`; keeps target name, `PrimitiveIds`, `StartPoint`.
Sources: `src/CutSense.Core/Session/EditCommands.cs` (`CopyText`), `src/CutSense.Core/Session/EditCommands.cs` (`Paste`), `src/CutSense.Core/Session/TreeCommands.cs` (`CopyMopsText`), `src/CutSense.Core/Session/TreeCommands.cs` (`PasteFormat`)

### [ ] Layer and Part clipboard objects with paste-target rules
Description: Entities and MOPs clipboard delivered; layers/Parts as clipboard objects and paste-target rules (context layer vs view selection vs active layer) not verified/delivered.
Acceptance: Copy layer/Part then paste into specified target; paste-target precedence documented and tested; IDs of pasted objects follow stable-ID rules (new IDs where required).

## Constraints

- Target limits for drawing size/entity count unspecified in legacy inputs; no limit stated here.
- Cache-conflict `Auto` values are resolution fallback only; not a third property state.
