# CAM operations: common model

WHAT: Shared model of all MOPs and Part: types, insertion, sources, context commands, shared properties, generation.
HOW: MOP = document object referencing sources by ID, producing toolpaths. Values resolve own > preset > auto > schema default (parameters-presets.md). Per-type matrix/behaviour: operations-2d.md, operations-vcarve.md, operations-3d.md, operations-lathe.md, backplot.md. Lead moves/tabs/side profile/region fill detail: toolpath-features.md. Tool libraries/storage/cache conflict: styles-libraries.md.

## Scope

Common to MOPs and Parts. Drawing-wide machining options and gcode creation: ../gcode/output.md, ../gcode/postprocessor.md. Part nesting composite: nesting.md. Display: ../ui/viewport.md, ../ui/workspace.md.

## Requirements

### [X] MOP types

Delivered types: Profile, Pocket, Drill, Engrave (operations-2d.md), V-Carve (operations-vcarve.md), Profile3D (operations-3d.md), Lathe (operations-lathe.md), NcFile (backplot.md). Each insertable from Machining menu/toolbar except Lathe (menu only).

Sources: `src/CutSense.Core/Model/Machining.cs` (`MopType`), `src/CutSense.Core/Cam/MopToolpaths.cs` (`MopToolpaths`)

### [ ] Plugin MOP types

Description: Plugins/scripting may add MOP types (../cad/scripting.md). Not delivered.
Acceptance: Plugin-registered type appears in insert menu and generates via same dispatch.

### [X] Inserting a MOP

Select one or more entities (2D/3D per type), then toolbar button or Machining menu. No selection → notice `Select drawing objects first.`, nothing created. MOP created in active Part (Part created when none exists), initially generated, selected in tree, properties shown in Inspector. MOPs copied/pasted within drawing and from another running instance (tree clipboard).

Sources: `src/CutSense.App/MainWindow.Commands.cs` (`MainWindow`), `src/CutSense.Core/Model/Machining.cs` (`Machining`), `src/CutSense.Core/Session/Workspace.cs` (`Workspace`)

### [X] Sources: Primitive IDs and Group IDs

PrimitiveIds: entity IDs MOP defined from, editable in Inspector More section as comma-separated numbers. GroupIds: group IDs; sources = listed entities + current members of listed groups, distinct, resolved at each generation, so membership changes reach toolpath on next generation. Selection containing whole groups at insert references groups + remaining entities individually. Missing entity/group: warning, generation proceeds without it (MissingSources/MissingGroups). Reassignment needed after adding objects, ID change via conversion, copying MOP.

Sources: `src/CutSense.Core/Model/Machining.cs` (`Mop`), `src/CutSense.Core/Model/Machining.cs` (`Machining`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [ ] Select Drawing Objects command

Description: Context command on Primitive IDs: highlights assigned objects red; normal selection + Ctrl+click add/remove; click empty space clears; Enter/middle click applies; Esc reverts.
Acceptance: After picking two circles, PrimitiveIds shows both IDs; Esc leaves old list. Ellipsis pick-in-drawing for Start Point follows same flow.

### [ ] Selected MOP sources highlighted in view

Description: When MOP(s) selected in tree, matching source entities highlighted in drawing view.
Acceptance: Selecting MOP highlights exactly its PrimitiveIds + group members.

### [X] MOP context-menu commands

Right-click MOP in tree:

- Copy, Cut, Paste, Paste format (applies copied MOP properties to selected MOP(s), keeping name and sources), Delete, Rename...
- Move up / Move down (disabled at ends), drag in tree onto MOP (insert at index) or Part (append): reorder/move between Parts.
- Include in machining / Exclude from machining toggle (tree checkbox same state). Disabled MOP: no toolpath generation output, no gcode.
- Generate toolpaths (this MOP only), Produce gcode (this MOP only; filename rule ../gcode/output.md), Speeds and feeds..., Toolpath to geometry (enabled only with generated path; feed moves become polylines of active layer, one undo step), Edit source file (NcFile only).

Reset to defaults per property: Inspector own-dot/reset (parameters-presets.md). No context-menu Reset command delivered.

Sources: `src/CutSense.App/MainWindow.Tree.cs` (`MainWindow`), `src/CutSense.App/DrawingTree.cs` (`DrawingTree`), `src/CutSense.Core/Session/Workspace.cs` (`Workspace`), `src/CutSense.Core/Cam/ToolpathGeometry.cs` (`ToolpathGeometry`)

### [X] Set start point

Pick command: click point in drawing; generators start at closest possible point (path ordering honoured where applicable: Profile contours, Drill holes, Engrave shapes, V-Carve chains). Stored in Start Point property (X,Y,Z text, blank = generator chooses); Editable in Inspector More.

Sources: `src/CutSense.App/MainWindow.Edit.cs` (`MainWindow`), `src/CutSense.Core/Model/Machining.cs` (`Mop`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`)

### [X] Identity and enable properties

Name (tree + gcode comment), Enabled, Tag (multi-line notes), Start Point. PrimitiveIds/GroupIds see Sources req above. Disabled MOP produces no toolpath, no gcode.

Sources: `src/CutSense.Core/Model/Machining.cs` (`Mop`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [X] Depth and planes properties

- Clearance Plane: Z offset from work plane clear of stock/holding devices; rapids/retracts go here.
- Stock Surface: Z where machining starts. Auto (Inherited, no preset value): Part stock surface when Part stock defined, else Machining stock surface; nothing when no stock defined. Lathe: half stock size Y.
- Target Depth: Z of final depth. Auto: Stock Surface − stock SizeZ (cuts through stock) when stock defined; nothing when undefined → schema default.
- Depth Increment: Z step per pass. Final Depth Increment: last pass depth (Profile/Pocket/Engrave only).
- Roughing Clearance: stock left after final cut, removed by later finishing pass; negative oversizes cut. Effective Profile/Pocket (+3D/Lathe siblings); accepted no-effect Drill/Engrave.
- Work Plane: XY/XZ/YZ; arc plane in gcode (G17/G18/G19, ../gcode/postprocessor.md).
- Target Depth above Stock Surface: clamped to Stock Surface + warning (DepthLevels).

Resolution order/placeholder behaviour: parameters-presets.md. Levels algorithm: operations-2d.md Common behaviours.

Sources: `src/CutSense.Core/Model/MopContext.cs` (`MopContext`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`), `src/CutSense.Core/Model/Machining.cs` (`Stock`)

### [X] Cutting parameters (shared)

- Cut Feedrate, Plunge Feedrate, Stepover Feedrate: see operations-2d.md Common behaviours.
- StepOver: fraction of tool diameter between parallel cuts (Profile/Pocket; Pocket fill step too).
- Cut Width, Inside/Outside, Corner Overcut, Cut Ordering, Milling Direction: Profile/Pocket, operations-2d.md.
- Max Crossover Distance: fraction of tool diameter for stay-at-depth transitions (operations-2d.md).
- Collision Detection: property Profile/Pocket only; no effect delivered (operations-2d.md [ ]).
- Optimisation Mode: New (default, nearest-neighbour ordering from Start Point) or None (generation order). Ordering applies where generator supports (Profile/Pocket/Drill/Engrave/V-Carve).
- Velocity Mode: Default (schema default) → Machining global value; ConstantVelocity (G64), ExactStop (G61) written by postprocessor (../gcode/postprocessor.md).
- Lead In/Out, Holding Tabs, Side Profile: composite, Profile/Pocket applicability in operations-2d.md matrix, behaviour toolpath-features.md.

Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`), `src/CutSense.Core/Cam/Options.cs` (`OptimisationMode`), `src/CutSense.Core/Post/GcodePost.cs` (`GcodePost`)

### [ ] Legacy Optimisation Mode ordering

Description: OptimisationMode.Legacy preserves ordering of earlier reference release. Delivered: enum value exists; generators treat any non-None mode alike (nearest-neighbour), no distinct Legacy ordering.
Acceptance: Legacy vs New produce reference-release order on same MOP set, both distinct from None.

Sources: `src/CutSense.Core/Cam/Options.cs` (`OptimisationMode`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`)

### [X] Tool and spindle (shared)

- Tool Number: library tool reference only (parameters-presets.md). 0 = no tool chosen → error, no toolpath. Number missing from library → error `tool T<n> is not in library`, no toolpath. Tool change between successive MOPs emitted by postprocessor (../gcode/output.md).
- Spindle Direction (CW/CCW/Off as postprocessor supports), Spindle Speed (RPM), Spindle Range (pulley/dial setting): stored per MOP, written by postprocessor.

Sources: `src/CutSense.Core/Model/MopContext.cs` (`MopContext`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`)

### [X] Custom MOP header/footer

CustomMopHeader/CustomMopFooter: multi-line gcode inserted before/after MOP moves. Macro expansion in header/footer text: ../gcode/postprocessor.md.

Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`), `src/CutSense.Core/Model/MopSchema.cs` (`MopProp`)

### [ ] Transform

Description: Experimental toolpath transform (P3). No schema property delivered.
Acceptance: Transform setting visibly transforms generated toolpath per setting.

### [X] Part object

Groups related MOPs (e.g. front/back faces); drawing may have many Parts. Fields: Enabled, Name (output file naming, ../gcode/output.md), Tag, OutFile (destination gcode, browse), MachiningOrigin (drawing point = X0,Y0 in gcode; null → Machining origin; replaces older gcode origin/offset properties), Stock, Nesting (nesting.md), Mops. No style/tool default fields on Part or Machining (tool library choice on Machining only, styles-libraries.md).

Stock: Material (info text), OffsetX/OffsetY (lower-left corner; e.g. −10,−20 = 10 left of X0, 20 below Y0), Surface (Z top), SizeX/SizeY/SizeZ, Color (#RRGGBB). Undefined when all sizes 0. Part stock defined → overrides Machining stock for Auto Stock Surface/Target Depth of its MOPs; undefined → Machining stock. Stock dimensions reach postprocessors/simulators as macros (../gcode/postprocessor.md, simulator.md).

Parts enabled individually; disabled Part excluded from generation/gcode. Part context menu: Produce gcode (Part only), Nest to point list (nesting.md), New part, Set active, Paste MOPs, Include/Exclude, Rename, Delete. No Part-only Generate command (Machining menu/Ctrl+T generate all enabled).

Sources: `src/CutSense.Core/Model/Machining.cs` (`Part`), `src/CutSense.Core/Model/Machining.cs` (`Machining`), `src/CutSense.Core/Model/Machining.cs` (`Stock`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [X] Toolpath generation

- Scopes: single MOP, or all enabled MOPs (enabled Part + enabled MOP). Generation synchronous, single-threaded, loops MOPs in order.
- Result stored per MOP with the ContentRevision at storing (toolpath state none, current or stale); warnings/info/statistics logged per MOP; display revision incremented, ContentRevision unchanged.
- Commands: MOP context menu (single MOP), Machining folder menu + Ctrl+T (all enabled). No Part-only generate command.

Sources: `src/CutSense.Core/Session/Workspace.cs` (`Workspace`), `src/CutSense.Core/Cam/MopToolpaths.cs` (`MopToolpaths`)

### [X] Automatic regeneration

Option AutoRegenerateToolpaths (default on): document/MOP changes debounce (250 ms timer) into one regeneration; entering Machining/Output stage also regenerates. Manual generation always available when option off.

Sources: `src/CutSense.Core/Session/Options.cs` (`OptionAttribute`), `src/CutSense.App/MainWindow.axaml.cs` (`MainWindow`)

### [ ] Off-UI-thread cancellable generation

Description: Generation runs off UI thread and is cancellable (design intent). Delivered: synchronous on calling thread, no cancellation.
Acceptance: Long generation does not block UI; cancel stops safely leaving previous toolpaths intact or cleared per stated rule.

## Constraints

- MOP names with parentheses sanitised in gcode comments (../gcode/output.md).
- Toolpaths not undoable; generation result replaces stored path per MOP.
