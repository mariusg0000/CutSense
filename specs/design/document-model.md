# Document model

WHAT: Defines the drawing document: its tree (layers, entities, machining, parts, MOPs), units, identifiers, the property value-state system, templates, the native file, and undo.
HOW: One document is one drawing. Entities are referenced from MOPs by numeric ID. Machining parameters are resolved from explicit values, styles, or automatic computation, and the resolved results are cached in the document so it is self-contained. Overall conventions are in [product-overview.md](product-overview.md).

> Superseded in part by [cam-parameters-presets.md](cam-parameters-presets.md): presets replace styles, two value states, tool chosen from the library.

## Scope

Covers the in-memory and on-disk structure of a drawing, plus drawing-level and layer-level properties. Entity types are in [cad-entities.md](cad-entities.md); MOP types in [cam-operations-common.md](cam-operations-common.md); system-wide libraries in [cam-styles-libraries.md](cam-styles-libraries.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [document-session.md](../implemented/document-session.md)

## Requirements

### [ ] Document tree

**Description:** (P1) A drawing has this fixed top structure:
- **Drawing** (root object, named after the file) with general settings and display settings (see below).
- **Layers** folder: any number of layers, each holding entities.
- **Machining** folder: drawing-wide machining options and any number of **Parts**; each Part holds an ordered list of MOPs.
At least one layer (named "Default") and one Part exist in a new drawing. Entities have a type icon, a name derived from the type, and the ID in brackets. The tree shows layer colours.

**Acceptance:** a new drawing contains Layers/Default and Machining; adding a MOP while no Part exists creates a Part automatically; the tree shows `Circle (1)` style labels.

### [ ] Entity IDs

**Description:** (P1) Every entity gets a unique positive integer ID within the drawing, assigned at creation and never reused while the drawing is open. IDs are stable across save/load. Converting an entity to another type (for example rectangle to polyline) produces a new ID. MOPs store the IDs of their source entities in a Primitive IDs list that can be edited as a comma-separated list. If a referenced ID no longer exists, the MOP shows a warning "no source shapes" and generates no toolpath.

**Acceptance:** deleting a source entity of a MOP produces the warning on the next generation; converting a source rectangle to a polyline leaves the MOP pointing at the old ID until reassigned.

### [ ] Drawing-level properties

**Description:** (P1) Selecting the root object shows:
- Name, Tag (free multi-line notes), Drawing Units (mm or inch).
- Display visibility: Show Toolpaths, Show Rapids, Show Direction Vectors (small arrow at start of each toolpath), Show Toolpath Normals, Show Cut Widths, Show Nests, Show Stock.
- Toolpath Visibility: All or Selected Only (only MOPs, or MOPs of Parts, selected in the tree).
- Cache Conflict Action: Unspecified, or a remembered choice for the cache conflict dialog (see [cam-styles-libraries.md](cam-styles-libraries.md)).
- Script: text included before every script entity (see [cad-scripting.md](cad-scripting.md)). (P3)

**Acceptance:** these settings persist in the file; Toolpath Visibility = Selected Only hides toolpaths of unselected MOPs.

### [ ] Drawing units

**Description:** (P1) A units selector on the toolbar switches between millimetres and inches. After a switch, the application asks whether the new unit also becomes the default for new drawings; Yes updates the global setting, No changes only the current drawing. Changing units never alters coordinates. Grid, default tool library (`Default-mm` / `Default-in`), style library suffix (`mm` / `in`), number formats, and fast plunge defaults follow the drawing units.

**Acceptance:** a 1.5 diameter circle remains 1.5 after switching mm to inch; the dialog is shown on every switch.

### [ ] Layers

**Description:** (P1)
- Properties: Name, Colour, Alpha (0 transparent to 1 opaque), Pen Width, Visible, Locked, Number of Entities (read-only), Tag, Script (P3).
- Exactly one layer is **active**; new entities go to it; the tree marks it with a green arrow. The active layer may be hidden.
- Operations (tree context menu): New layer (becomes active; colour from the Default Layer Color setting), Set as active, Hide, Hide all but this, Show, Show all, Clear (delete all entities in layer), Select all on layer, Cut/Copy/Paste, Delete, Rename (F2 or slow double click).
- Hidden layers' entities are not drawn and are excluded from Select All and from Zoom To Fit; the tree greys them. Space toggles Hide/Show of selected layers, Parts, and MOPs.
- **Locked** layers (Ctrl+Space toggles): entities are drawn if visible but cannot be selected in the drawing view (they remain selectable in the tree and still serve as snap targets).
- Entities move between layers by drag and drop in the tree, or cut/copy/paste. Paste into a layer's own context menu targets that layer; paste from the drawing view or Edit menu targets the selected layer, else the active layer.
- A layer's pen width and colour are used for printing.

**Acceptance:** locked-layer entities cannot be picked with the mouse yet can be selected in the tree; Clear on a layer leaves the layer present and empty.

### [X] Entity visibility

**Description:** (P1) Every entity has a **Visible** flag (default true), independent of its layer. An entity is drawn, picked, snapped to, counted in Zoom To Fit and Select All, printed and exported (DXF, STL) only when its layer and the entity itself are visible. Hiding is display-only: MOPs whose sources are hidden still generate toolpaths and gcode, so hiding never silently changes the output. The flag is saved with the entity (only when false) and toggled by the Browser eye, Space (in the view), the context menu and the Inspector; it is allowed in every workspace and is undoable.

**Rationale:** hiding lets the user work on part of a busy drawing without deleting or moving layers; keeping toolpaths unaffected avoids gcode changing because of a view choice.

**Acceptance:** hiding a circle removes it from the view, picking, print and export but its Profile MOP still produces the same gcode; a saved and reloaded file keeps the hidden state.

**Approval:** approved 2026-10-08.

**Implemented:** [document-session.md](../implemented/document-session.md#groups-and-entity-visibility).

### [X] Groups

**Description:** (P1) A group is a named set of entities handled as one unit. Membership is stored on the entity (one group per entity, one level, no nesting); a group may span layers and disappears when its last member leaves or is deleted. Group ids are never reused. Edit - Group (Ctrl+Shift+G) groups the selected entities (already grouped ones move to the new group); Edit - Ungroup (Ctrl+Alt+G) dissolves the groups of the selection; both are CAD edits (blocked in Machining) and undoable. Copies, clones and pasted entities are not grouped. Clicking or box-selecting a member in the view selects the whole group; the Browser lists groups under a top-level Groups node (eye, member count, rename with F2, members as children) and can select a single member. Hiding a group hides all its members; deleting a selected group deletes its members. MOPs can reference groups (see [cam-operations-common.md](cam-operations-common.md)). Saved files keep groups and memberships.

**Rationale:** one toolpath can cover a set of shapes that belong together and keeps covering them when shapes are added to or removed from the group; a group is one unit for selection, visibility and machining.

**Acceptance:** Ctrl+Shift+G on three circles then a click on one selects all three; Ctrl+Z restores the previous state; hiding the group hides all three; a Profile MOP on the group machines every member, including one added later; the file round-trips groups.

**Approval:** approved 2026-10-08. Out of scope: nested groups, group colour or style, drag and drop of members in the Browser.

**Implemented:** [document-session.md](../implemented/document-session.md#groups-and-entity-visibility).

### [ ] Property value states (Default / Auto / Value)

**Description:** (P1) Many MOP, Part, Machining, and Style properties have three states shown by an icon next to the name:
- **Default:** value comes from the governing CAM Style; displayed in grey italics showing the resolved value.
- **Auto:** value is computed (for example Target Depth from the stock thickness).
- **Value:** explicit user value, overriding the style.
Clicking the icon or right-clicking the property opens a menu to choose the state. The menu has an "Inherited style" command showing which style supplies the value. Basic view hides rarely used properties; Advanced shows all; Basic still shows any property whose value differs from its default.

**Acceptance:** setting a property to Default makes it follow later changes of the style; Inherited style names the exact style and level.

### [ ] Property cache

**Description:** (P1) The resolved value of every Default/Auto property is stored in the document. On load or regeneration, if the freshly resolved value differs from the cached one, a conflict dialog shows property name, style name, and both values with three choices: use new value, use existing value (which converts the property to an explicit Value), cancel the current action (value stays Default). A checkbox "same action for all conflicts" applies the choice until the file is closed. The setting Cache Conflict Action at drawing level can preset the choice.

**Acceptance:** after editing a style used by a MOP, opening the drawing shows the dialog once per changed property; a drawing sent to another computer without the style libraries still generates identical gcode.

**Rationale:** prevents silent changes to existing toolpaths when a shared style changes and makes drawings portable.

### [ ] Templates and new drawings

**Description:** (P1)
- File - New creates an empty drawing using the Drawing Template from the configuration if set; the template may carry post processor, fast plunge height, stock, entities, and MOPs.
- File - New from template creates a drawing from a chosen template file in the templates folder; changes never affect the template. Out file settings in the template are kept.
- Opening a non-native file (DXF, mesh, ...) also applies the template's format and properties.
- One sample template is shipped: a nameplate with raised lettering whose text is editable by double click. (P3)

**Acceptance:** saving a drawing created from a template never modifies the template file.

### [ ] Native file format

**Description:** (P1) CamAll files use the extension `.camall`, a UTF-8, human-readable, versioned text format (proposed: JSON, see [platform-architecture.md](platform-architecture.md)). Content: format version; drawing properties; layers with entities (all entity properties, transform matrix, IDs, tag); Machining with Parts and MOPs (explicit values, value states, cached resolved values, primitive IDs); embedded copies of the stock, and any style/tool data needed to reproduce the resolved values; links (relative paths) to external files such as bitmaps. A reader rejects files with a newer major format version with a clear message and loads older minor versions. Unknown properties are preserved on save.

**Acceptance:** save, close, load reproduces identical toolpaths and gcode; the file diff between two saves of an unchanged drawing is empty.

### [ ] Saving, backups, and recent state

**Description:** (P1) Save and Save As. A configurable number of backups (default proposed 2) are kept as `file.b1` (newest), `file.b2`, ... next to the file whenever a native file, library, or post processor file is overwritten. Unsaved-change indicator in the title; prompt on close.

**Acceptance:** with 2 backups, after three saves b1 holds the previous version and b2 the one before.

### [ ] Undo and redo

**Description:** (P1) Ctrl+Z / Ctrl+Y (toolbar arrows) undo and redo all document changes: entity creation, edit, delete, transform, property change, MOP and layer operations, including deleting a layer. History depth is configurable (proposed default 100). Toolpath regeneration is not an undoable step but its results follow the document state.

**Acceptance:** undoing the deletion of a layer restores the layer and all its entities with their IDs.

### [ ] Clipboard

**Description:** (P1) Cut, Copy, Paste for entities, layers, MOPs, and Parts. Clipboard content can be pasted into another running instance of the application, including MOPs. "Paste format" (Shift+Ctrl+V) copies all properties except name and source entity IDs from a copied MOP (or entity format where applicable) onto the selected MOP; it can also target a CAM Style (see [cam-styles-libraries.md](cam-styles-libraries.md)).

**Acceptance:** copying a MOP in instance A and pasting in instance B produces an equal MOP; Paste format keeps the target's name and primitive IDs.

### [ ] Tree interaction

**Description:** (P1) Selecting a tree node selects the entity in the view and vice versa. Selecting a MOP highlights its source entities in the view. MOPs can be reordered and moved between Parts by dragging (a horizontal bar shows the drop position); Parts reorder likewise. Rename with F2. Delete removes selected items. Space toggles enabled state. Optional focus mode (setting Selected Entity Focus): selecting an entity in the view expands its layer and scrolls the tree to it. Splitter between tree and property grid is draggable; column widths in the property grid are adjustable.

**Acceptance:** dragging a MOP onto another Part changes its position in the output gcode order.

## Open Questions

- Maximum drawing size and entity count targets are not stated by the reference product; they are fixed during architecture work.
