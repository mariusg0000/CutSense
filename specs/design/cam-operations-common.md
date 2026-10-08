# CAM operations: common model

WHAT: Defines machining operations (MOPs) in general: types, insertion, source-object assignment, context-menu commands, the properties shared by all or most MOPs, and the Part object that groups MOPs.
HOW: A MOP is a document object referencing source entities by ID and producing toolpaths. Property values resolve through Default/Auto/Value states and the style chain ([document-model.md](document-model.md), [cam-styles-libraries.md](cam-styles-libraries.md)). Type-specific properties are in [cam-operations-2d.md](cam-operations-2d.md), [cam-operations-3d.md](cam-operations-3d.md), [cam-operations-lathe.md](cam-operations-lathe.md), and [cam-ncfile-backplot.md](cam-ncfile-backplot.md); shared toolpath features in [cam-toolpath-features.md](cam-toolpath-features.md).

> Superseded in part by [cam-parameters-presets.md](cam-parameters-presets.md): presets replace styles, two value states, tool chosen from the library.

## Scope

Everything common to MOPs and Parts. Drawing-wide machining options and gcode creation are in [gcode-output.md](gcode-output.md). The Part's nesting composite is detailed in [cam-nesting.md](cam-nesting.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cam-p1-operations.md](../implemented/cam-p1-operations.md)

## Requirements

### [ ] MOP types

**Description:** Types and phases:
- **Profile** (P1): 2.5D cut inside or outside a shape; holding tabs, lead moves, side profile.
- **Pocket** (P1): clears the interior of shapes; islands from nested shapes (for example raised lettering).
- **Drill** (P1): drilling at point lists or circle centres with canned cycles; spiral milling of larger holes; custom script macros.
- **Engrave** (P1): follows lines, including 3D lines of varying Z.
- **V-Carve** (P1): carves closed shapes with a V cutter; depth follows the shape's width; flat areas and inlay ([cam-operations-vcarve.md](cam-operations-vcarve.md)).
- **3D Profile** (P2): machines mesh surfaces by waterline or scanline, with roughing and finishing, front and back faces, and mold.
- **Lathe** (P3): turning in the XZ plane from XY profile lines.
- **NC File** (P3): not drawing-based; includes external gcode and can display it as a back plot.
Plugins (P3) may add types ([cad-scripting.md](cad-scripting.md)).

**Acceptance:** each type is insertable from the Machining menu (toolbar except Lathe); a type outside the current phase is absent.

### [ ] Inserting a MOP

**Description:** (P1) Select one or more suitable entities (2D or 3D according to the type) and press the toolbar button or use Machining menu; the MOP is created in the active Part (a Part is created if none exists), is selected, and its properties appear in the grid. MOPs can also be created by copy and paste inside the drawing or from another running instance. When MOPs are selected in the tree, all their visible source entities are highlighted in the view.

**Acceptance:** inserting Profile with a circle selected adds a Profile in the active Part referencing the circle's ID.

### [ ] Source objects (Primitive IDs)

**Description:** (P1) The **Primitive IDs** property (Advanced view) lists the entity IDs the MOP is defined from. It can be edited as comma-separated numbers, by its ellipsis button, or by the context command **Select Drawing Objects**, which highlights the assigned objects in red, allows normal selection with Ctrl+click to add and remove, a click on empty space to clear, Enter or middle click to apply, and Esc to revert. Reassignment is needed when objects are added, when an object's ID changed through conversion, and after copying a MOP.

A MOP can also reference **groups** (Group IDs property, Advanced view). Its sources are the listed entities plus the current members of the listed groups, resolved at each generation, so membership changes reach the toolpath on the next generation. Adding a MOP from a selection that contains whole groups references those groups and the remaining entities individually. A group that no longer exists gives the same warning as a missing source entity. See [document-model.md](document-model.md#-groups).

**Acceptance:** after Select Drawing Objects with two circles chosen, Primitive IDs shows both IDs; Esc leaves the old list.

### [ ] MOP context-menu commands

**Description:** (P1) Right click on a MOP:
- **Enable / Disable:** a disabled MOP is greyed, hides its toolpaths and is excluded from gcode (Space toggles).
- **Set start point:** click a point; the operation starts at the closest possible point; shown as a draggable red circle; coordinates are in **Start Point** (editable; ellipsis picks in the drawing).
- **Cut, Copy, Paste, Paste format:** Paste format copies most properties from a copied MOP to the selected MOP keeping name and source objects; it can also write into a CAM Style.
- **Delete, Rename.**
- **Reset to defaults:** all properties become Default.
- **Generate toolpaths:** for this MOP only.
- **Produce gcode:** for this MOP only; the suggested file name is `<drawing name>.<part name>.<mop name>.nc` ([gcode-output.md](gcode-output.md)).
- **Toolpaths to geometry** (P3): creates polylines from the toolpaths for editing, use as sources, or DXF export.
- MOPs are reordered or moved between Parts by dragging in the tree.
- The **Inherited style** command from [document-model.md](document-model.md).

**Acceptance:** Reset to defaults sets every property to the Default state; Toolpaths to geometry produces polylines of the generated moves.

### [ ] Common property list: identity and enable

**Description:** (P1)
- **Name:** descriptive name, output as a comment in gcode.
- **Enabled:** true shows toolpaths and includes gcode; false ignores the MOP.
- **Primitive IDs:** see above.
- **Style:** CAM Style supplying defaults ([cam-styles-libraries.md](cam-styles-libraries.md)).
- **Tag:** multi-line notes.
- **Start Point:** see above.

**Acceptance:** a disabled MOP produces no gcode and no toolpath display.

### [ ] Common property list: depth and planes

**Description:** (P1)
- **Clearance Plane:** Z offset from the work plane that is clear of stock and holding devices for rapid moves.
- **Stock Surface:** Z of the stock surface where machining starts; Auto uses the Part or Machining stock.
- **Target Depth:** Z coordinate of the final machining depth; Auto uses stock surface and stock Z size so the MOP cuts through the stock.
- **Depth Increment:** Z step of each pass; the number of passes follows.
- **Final Depth Increment:** depth step of the final pass.
- **Roughing Clearance:** stock to leave after the final cut, removed later by a finishing pass; negative values oversize the cut. Applies to Profile, Pocket, 3D Profile, Lathe.
- **Roughing / Finishing:** which pass kind a 3D Profile or Lathe MOP performs (only those types).
- **Work Plane:** XY, XZ or YZ; arc moves lie in this plane (G17, G18, G19).
- Target Depth above Stock Surface is clamped to the Stock Surface with a warning.

**Acceptance:** Stock Surface 0, Target Depth -6, Depth Increment 2 gives passes at -2, -4, -6; Final Depth Increment 0.5 gives -2, -4, -5.5, -6.

### [ ] Common property list: cutting parameters

**Description:** (P1)
- **Cut Feedrate:** feed when cutting. **Plunge Feedrate:** feed when plunging. **Stepover Feedrate:** feed for crossover moves.
- **Cut Width:** total width of the cut; more than the tool diameter gives parallel cuts.
- **StepOver:** step between parallel cuts, a fraction 0 to 1 of the cutter diameter.
- **Cut Ordering:** depth first, or all cuts on one level first.
- **Max Crossover Distance:** fraction 0 to 1 of tool diameter allowed for a horizontal transition; beyond it the tool retracts to the clearance plane, rapids and plunges.
- **Milling Direction:** Conventional, Climb, Mixed.
- **Inside / Outside:** cut inside or outside the shape; for open shapes the point order picks the side.
- **Collision Detection:** ensures adjacent toolpaths do not overlap; multiple toolpaths are unioned.
- **Corner Overcut:** adds a move into inside corners the tool radius cannot reach, for fitting parts such as slot joints or inlays (stock is overcut).
- **Optimisation Mode:** ordering of toolpaths in output: **New** (improved optimiser), **Legacy** (ordering of the earlier reference release), **None** (generation order). Default New.
- **Velocity Mode:** look-ahead smoothing in the controller: Constant Velocity (G64), Exact Stop (G61), or Default (the global value under Machining options).
- **Lead In Move**, **Lead Out Move**, **Holding Tabs**, **Side Profile:** composite properties, see [cam-toolpath-features.md](cam-toolpath-features.md).

**Acceptance:** Climb vs Conventional reverses the cut direction around a closed shape; Max Crossover Distance 0 forces a retract between every pass.

### [ ] Common property list: tool and spindle

**Description:** (P1)
- **Tool Number:** identifies the tool; a change between successive MOPs emits a tool change; 0 means no tool change; used to look up the tool library.
- **Tool Diameter:** diameter in drawing units; 0 takes the diameter from the library entry.
- **Tool Profile:** EndMill, BullNose, BallNose, Vcutter, Drill, Lathe; Unspecified uses the library profile.
- **Spindle Direction:** CW, CCW, Off. **Spindle Speed:** RPM. **Spindle Range:** pulley number or dial setting.
- The library comes from the Part (**Tool Library**) or the Machining folder; blank means `Default-<units>`.

**Acceptance:** Tool Diameter 0 with Tool Number 2 uses the library diameter of tool 2; Tool Number 0 emits no tool change code.

### [ ] Common property list: custom gcode and transform

**Description:**
- **Custom MOP Header** and **Custom MOP Footer:** multi-line gcode inserted before and after the MOP (P1). Post-processor macros are expanded in them ([gcode-postprocessor.md](gcode-postprocessor.md)).
- **Transform:** experimental toolpath transform (P3).

**Acceptance:** a header text appears in the gcode directly before the MOP's first move.

### [ ] Part object

**Description:** (P1) Groups related MOPs; a drawing may have many Parts (for example front and back faces of a box). Parts can be enabled or disabled individually (Space toggles). Context menu: Generate toolpaths (Part only), Produce gcode (Part only), Nest to point list ([cam-nesting.md](cam-nesting.md)). Right clicking the Machining folder (or Ctrl+T) generates toolpaths of all enabled MOPs. Properties:
- **Enabled:** included in display and gcode if true.
- **Name:** used to build file names for output.
- **Machining Origin:** drawing point used as X=0, Y=0 in the gcode (replaces the older gcode origin and offset properties of the reference product); shown as an X icon that can be dragged; ellipsis picks in the drawing.
- **Nesting:** composite, see [cam-nesting.md](cam-nesting.md) (P3).
- **Out File:** destination gcode file; a browse button.
- **Stock:** block of material: **Material** (information text), **Stock Offset** (X and Y of the lower-left corner; -10,-20 puts it 10 left of X=0 and 20 below Y=0), **Stock Surface** (Z of the top), **Stock Size** (X, Y, Z dimensions), **Color**. Undefined if all sizes are 0. A Part's stock overrides the Machining stock for all its MOPs. Auto Stock Surface and Auto Target Depth of MOPs use it. Stock dimensions go to simulators through post processor macros.
- **Style**, **Style Library**: default for the Part's MOPs.
- **Tag**, **Tool Diameter**, **Tool Library**, **Tool Number**, **Tool Profile** defaults for the Part (same meaning as in MOPs).
- Unspecified Part properties use the Machining-level ones; define shared values once at Machining level.

**Acceptance:** a Part with its own stock uses it for Auto depths while another Part uses the Machining stock; Produce gcode on a Part writes only its enabled MOPs.

### [ ] Toolpath generation commands

**Description:** (P1) Generate toolpaths per MOP, Part, or whole drawing (Ctrl+T). Generation runs off the UI thread, is cancellable, and reports each MOP's duration/length per the Diagnostic Level ([ui-workspace.md](ui-workspace.md)). Warnings (for example no source shapes, tab not applicable) go to the message window. Toolpaths regenerate automatically when a MOP property or its source changes and the MOP is visible.

**Acceptance:** changing Depth Increment re-generates the displayed toolpath; Generate on a MOP leaves other MOPs unchanged.

## Open Questions

- Toolpath re-generation on every property change may be slow for 3D; a setting for manual regeneration is proposed in [config-system.md](config-system.md).
