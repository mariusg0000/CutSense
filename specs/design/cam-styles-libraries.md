# CAM styles and tool libraries

WHAT: Defines CAM Styles (reusable default parameter sets with inheritance), style libraries, tool libraries, their properties, naming macros, and the System-tab management commands.
HOW: Styles and tools live in system-wide library files outside any drawing, shown in the System tab ([ui-workspace.md](ui-workspace.md)). Drawings reference them by name, but cache every resolved value in the document ([document-model.md](document-model.md)), so a drawing stays reproducible without the libraries.

> Superseded in part by [cam-parameters-presets.md](cam-parameters-presets.md): presets replace styles, two value states, tool chosen from the library.

## Scope

Library content, lookup rules, and management commands. The value-state system (Default/Auto/Value) and the property cache conflict dialog are specified in [document-model.md](document-model.md); this document gives the lookup chain they rely on. Library file locations are in [config-system.md](config-system.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [cam-p1-operations.md](../implemented/cam-p1-operations.md)

## Requirements

### [ ] CAM Style

**Description:** (P1) A CAM Style is a named set of default values for MOP properties ([cam-operations-common.md](cam-operations-common.md)). A MOP property in the Default state takes its value from the governing style, so changing a style changes every MOP that uses it. Styles have:
- **Name** and **Parent Style:** a style can be based on another; an unset parent means the default style. Properties left at Default in a style are inherited from its parent chain.
- The same properties as MOPs: any property a MOP type has can be set in a style, and each can be Default, Auto or Value in the style too.
- A **New CAM style variant** command creates a style inheriting from the selected one.
- Styles replace the "templates" of earlier products; copying a MOP's settings into a style is done by Paste format (below).

**Acceptance:** a child style with only Cut Feedrate set to Value takes all other properties from its parent; changing the parent's Depth Increment changes the child's MOPs.

### [ ] Style resolution chain

**Description:** (P1) For a MOP property in Default state the value comes from the first of: the MOP's Style; the containing Part's Style; the Machining object's Style; the **default style**. The default style is the style with an empty name in the library, always present and never renamable or removable. A style named in several libraries is picked using the **Style Library** property of the Part or Machining object. The default style should hold the values commonly used so that few other styles are needed.

**Acceptance:** with Style blank on a MOP and a Part style S, values come from S; deleting S's library leaves the cached values unchanged but flags the missing style.

### [ ] Style libraries

**Description:** (P1) Styles are grouped into libraries, for example per material or per unit system. The shipped libraries are `Standard-mm` and `Standard-in`; a library can be named for a material, such as `Aluminium-mm`. The **Style Library** property of Machining and Part can hold macros: `{$Material}` expands to the stock material name, and `{$Units}` to `mm` or `in`. When it is empty the search order is `{$Material}-{$Units}` (if a stock material is defined), then `Standard-{$Units}`. P3: shipped example libraries per material (macros for typical materials).

**Acceptance:** stock material "Wood" with mm units searches `Wood-mm` first and then `Standard-mm`.

### [ ] Style management commands

**Description:** (P1) In System tab - CAM Styles: styles and libraries can be cut, copied, pasted, deleted, renamed (right click or F2); styles can be moved between libraries by drag and drop; **Reload** reloads the library from disk after external changes or changes by another instance; **Save** writes the library to disk (also done by Tools - Save settings and automatically at exit when that option is on); **Refresh** discards unsaved edits (restore from disk). **Paste format** on a style copies the properties of a copied MOP into the style.

**Acceptance:** dragging a style onto another library moves it; Paste format copies the cut feedrate and depth increment of the copied MOP to the style.

### [ ] Tool library

**Description:** (P1) Tool libraries are in System tab - Tool Libraries. Multiple libraries are allowed (for materials, units, jobs, or a master library with job palettes). Shipped: `Default-mm` and `Default-in`. A drawing selects a library through **Tool Library** in Machining options or in a Part; the Part's takes precedence. If none is set, the default library for the drawing units is used. A MOP's **Tool Number** looks up the tool in that library. Rules:
- Tool numbers can also be set at Machining and Part level: the machining-level tool is the default for everything; the Part's overrides it for all its MOPs unless a MOP has a non-zero tool number of its own.
- Properties set explicitly in a MOP (Tool Diameter, Tool Profile) take precedence over the library; a zero diameter or Unspecified profile uses the library.
- A tool number may have no library entry; then the MOP must define its diameter and profile.
- Library commands: New Library (main menu or by copy and paste), cut, copy, paste, delete, rename, move with contents; New tool, delete, drag between libraries; **Refresh** (restore saved values), **Reload**, **Save** (to a text file in the tools folder of the system folder; Tools - Browse System Folder opens it); renumbering a tool by changing its Index shifts following tools if the number is taken.

**Acceptance:** MOP Tool Number 3 with library tool 3 diameter 6 and MOP Tool Diameter 0 uses 6; a MOP with diameter 4 uses 4.

### [ ] Tool properties

**Description:** (P1) A tool has these properties; those marked (info) are informational in P1 and used by the speeds and feeds calculator in P2 ([utilities-tools.md](utilities-tools.md)):
- **Index:** unique tool number within the library; used in gcode tool changes; should match the controller's tool table.
- **Name:** shown in drop-downs; may be generated through the library's Tool Name Format.
- **Diameter:** diameter of the cutting part, used for offsets; for V cutters, the cut diameter at typical depth.
- **Tool Profile:** End Mill, Bull Nose, Ball Nose, V-Cutter, Drill, Lathe.
- **Tool Change:** text output to gcode at a tool change in preference to the post processor's default tool change definition, for this tool only.
- **Comment:** text available to the post processor as the `{$tool.comment}` macro in the ToolChange section.
- **Axial Depth Of Cut** (info): maximum Z depth of cut. **Radial Depth Of Cut** (info): maximum stepover for crossover cuts.
- **Coating** (info), **Flute Length** (info), **Flutes** (info; number of teeth), **Helix Angle** (info), **Length** (info; total length from the collet), **Material** (info; of the cutter), **Max Ramp Angle** (info; for future lead calculations), **Notes** (info), **Part Code** (info; catalogue identifier), **Shank Diameter** (info), **Tooth Load** (info; feed per tooth), **Vee Angle** (included angle of a V cutter in degrees; used by the V-Carve operation, [cam-operations-vcarve.md](cam-operations-vcarve.md)).

**Acceptance:** a tool with Tool Change text emits that text instead of the post's default tool change block; the Comment property expands in the macro.

### [ ] Tool name format and renaming

**Description:** (P1) Each library has a **Tool Name Format** expression with the macros `{$diameter}`, `{$flutes}`, `{$index}`, `{$length}`, `{$partcode}`, `{$profile}`, `{$veeangle}`. Names are recalculated when tool properties change; the library context command **Rename all tools** applies a changed format to all tools. Example: `{$diameter} mm - {$profile} - z={$flutes}` gives `6 mm - End Mill - z=2`.

**Acceptance:** changing the format and choosing Rename all tools renames every tool; editing a tool's diameter updates its name.

### [ ] Library storage and sharing

**Description:** (P1) Style libraries, tool libraries, and post processors are plain-text, human-readable files in the system folder (format proposed in [platform-architecture.md](platform-architecture.md)); each overwrite creates numbered backups as for drawings ([document-model.md](document-model.md)). Because drawings cache resolved values, sharing a drawing does not require sharing libraries. Materials and Machine Definitions folders exist but are empty and reserved.

**Acceptance:** after saving a library, the file and a `.b1` backup exist.

### [ ] Cache conflict dialog

**Description:** (P1) Specified in [document-model.md](document-model.md). Triggers specific to libraries: a style value changed, or an Auto value input changed (for example stock size).

**Acceptance:** see [document-model.md](document-model.md).

## Open Questions

- The reference product marks many tool properties as informational only; CutSense keeps them so P2 speed and feed features can use them.
